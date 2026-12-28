# ============================================================================
#  deploy-aspire.ps1 - Deploy Aspire Dashboard ke Docker server + SSL
#
#  Target akhir : https://monitorjayasakti2.edigitalinformatika.my.id
#  Server SSH   : ubuntu@43.173.21.81 (Docker + nginx aaPanel + certbot)
#  Container    : jayasakti-aspire-dashboard (127.0.0.1:17101 -> container 18888)
#                 + OTLP gRPC 127.0.0.1:17102, OTLP HTTP 127.0.0.1:17103
#
#  Keamanan dashboard:
#    - Frontend memakai BrowserToken authentication (bukan anonymous), jadi
#      harus login lewat /login?t=<token>.
#    - Token dikunci (tidak diacak tiap restart) agar URL login tetap sama.
#    - Endpoint OTLP dan telemetry API memakai ApiKey authentication.
#    - SSL terminating di nginx + Let's Encrypt (certbot webroot).
#
#  Cara pakai:
#    .\deploy-aspire.ps1
#    .\deploy-aspire.ps1 -Password 'password-lain'
#    .\deploy-aspire.ps1 -BrowserToken 'token-baru' -OtlpApiKey 'api-key-baru'
#    .\deploy-aspire.ps1 -GenerateOnly    # hanya menghasilkan paket deploy lokal
#
#  Butuh modul PowerShell: Posh-SSH (SSH + upload SFTP).
# ============================================================================

[CmdletBinding()]
param(
    [string]$Server = '43.173.21.81',
    [string]$User = 'ubuntu',
    [string]$Password = 'srikuning38@@',
    [string]$Domain = 'monitorjayasakti2.edigitalinformatika.my.id',
    [string]$RemoteDir = '/opt/jayasakti/aspire-dashboard',
    [string]$DashboardImage = 'mcr.microsoft.com/aspire/dashboard:17.0.1',
    # Token login dashboard. Default = token dari URL login yang dipakai sekarang.
    [string]$BrowserToken = 'dbb38cb0b41f56102d01fec90258390c',
    # Default HARUS sama dengan -DashboardApiKey di deploy-api.ps1, supaya API
    # langsung bisa mengirim OTLP ke dashboard ini. Dulu default-nya acak setiap
    # deploy, jadi API tidak pernah dapat key yang cocok (dan kalaupun endpoint
    # diset, auth OTLP-nya tetap ditolak).
    [string]$OtlpApiKey = '80133dc730a7d74b5b2e7e419e2f58822500258046b08a3491e815ee6d84b8d5',
    [int]$HostPort = 17101,
    [int]$HostOtlpGrpcPort = 17102,
    [int]$HostOtlpHttpPort = 17103,
    [switch]$AllowAnonymous,
    # Hanya menghasilkan paket deploy (compose/nginx/env/install.sh) di folder
    # temp lokal tanpa menyentuh server. Berguna untuk verifikasi.
    [switch]$GenerateOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$AcmeDir = '/opt/jayasakti/acme'
$NginxBin = '/www/server/nginx/sbin/nginx'
$NginxConfPath = "/www/server/panel/vhost/nginx/$Domain.conf"
$RemoteTmp = '/tmp/jayasakti-aspire-deploy'
$TempRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'jayasakti-deploy-aspire'
$Staging = Join-Path $TempRoot 'stage'
$ZipPath = Join-Path $TempRoot 'jayasakti-aspire.zip'

if ([string]::IsNullOrWhiteSpace($OtlpApiKey)) {
    # 128+ bit acak (64 hex char) sesuai rekomendasi dokumentasi Aspire.
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $OtlpApiKey = ([System.BitConverter]::ToString($bytes) -replace '-', '').ToLowerInvariant()
}

function Write-LfFile {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Content
    )
    $normalized = $Content -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText($Path, $normalized, (New-Object System.Text.UTF8Encoding($false)))
}

function Render-Template {
    # Mengganti placeholder __NAMA__ pada template dengan nilai dari $Values.
    param(
        [Parameter(Mandatory)][string]$Template,
        [Parameter(Mandatory)][hashtable]$Values
    )
    $result = $Template
    foreach ($key in $Values.Keys) {
        $result = $result.Replace($key, [string]$Values[$key])
    }
    return $result
}

function New-PosixZip {
    # Compress-Archive di Windows PowerShell 5.1 menulis pemisah path '\' ke dalam
    # arsip. Di Linux, 'unzip' mengeluh ("appears to use backslashes as path
    # separators") dan keluar dengan kode 1. Karena itu arsip dibuat manual agar
    # semua nama entri memakai '/' (POSIX).
    param(
        [Parameter(Mandatory)][string]$SourceDirectory,
        [Parameter(Mandatory)][string]$DestinationPath
    )
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $DestinationPath) {
        Remove-Item -LiteralPath $DestinationPath -Force
    }

    $baseDir = (Resolve-Path -LiteralPath $SourceDirectory).ProviderPath.TrimEnd('\', '/')
    $archive = [System.IO.Compression.ZipFile]::Open($DestinationPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $files = Get-ChildItem -LiteralPath $baseDir -Recurse -File -Force
        if (-not $files) { throw "Tidak ada file untuk dipaketkan: $baseDir" }
        foreach ($file in $files) {
            $entryName = $file.FullName.Substring($baseDir.Length + 1).Replace('\', '/')
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive,
                $file.FullName,
                $entryName,
                [System.IO.Compression.CompressionLevel]::Optimal
            )
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Invoke-Remote {
    param(
        [Parameter(Mandatory)][string]$Command,
        [int]$Timeout = 900,
        [string]$Step = '',
        # Label singkat pengganti perintah panjang di log (mis. install.sh).
        # Tanpa ini seluruh isi perintah dicetak, termasuk teks pesan error,
        # sehingga layar terlihat seolah ada kegagalan walau tidak ada.
        [string]$Label = ''
    )
    if ($Label) {
        Write-Host "    > $Label" -ForegroundColor DarkGray
    }
    else {
        Write-Host "    > $Command" -ForegroundColor DarkGray
    }
    $result = Invoke-SSHCommand -SessionId $script:sshSession.SessionId -Command $Command -Timeout $Timeout
    if ($result.Output) { $result.Output | ForEach-Object { Write-Host "    $_" } }
    if ($result.Error) { $result.Error | ForEach-Object { Write-Host "    $_" -ForegroundColor Yellow } }
    if ($result.ExitStatus -ne 0) {
        $tail = @()
        if ($result.Output) { $tail += @($result.Output) }
        if ($result.Error) { $tail += @($result.Error) }
        $tailText = (@($tail) | Select-Object -Last 20 | ForEach-Object { "    $_" }) -join "`n"
        $label = if ($Step) { " [$Step]" } else { '' }
        $message = "Perintah remote gagal$label (exit code $($result.ExitStatus))."
        if ($tailText) { $message = $message + "`n  Output terakhir:`n$tailText" }
        throw $message
    }
}

$sshSession = $null
$sftpSession = $null

try {
    # --- 1. Siapkan paket deploy (compose + nginx + env + install.sh) -------
    if (Test-Path $TempRoot) { Remove-Item $TempRoot -Recurse -Force }
    New-Item -ItemType Directory -Path $Staging -Force | Out-Null

    $anonymous = if ($AllowAnonymous) { 'true' } else { 'false' }
    # Saat anonymous aktif semua mode auth dimatikan, token diabaikan.
    $frontendAuth = if ($AllowAnonymous) { 'Unsecured' } else { 'BrowserToken' }
    $otlpAuth = if ($AllowAnonymous) { 'Unsecured' } else { 'ApiKey' }
    $apiAuth = if ($AllowAnonymous) { 'Unsecured' } else { 'ApiKey' }

    $composeTemplate = @'
name: jayasakti-aspire-dashboard

services:
  dashboard:
    image: __IMAGE__
    container_name: jayasakti-aspire-dashboard
    restart: unless-stopped
    environment:
      ASPNETCORE_URLS: "http://+:18888"
      # nginx mengakhiri SSL dan meneruskan X-Forwarded-Proto: https. Tanpa ini
      # dashboard melihat request sebagai http, lalu menolak WebSocket Blazor
      # (Origin https != scheme http) dan UI tidak pernah update.
      ASPNETCORE_FORWARDEDHEADERS_ENABLED: "true"
      ASPIRE_DASHBOARD_APPLICATION_NAME: "jayasakti2"
      ASPIRE_DASHBOARD_PERSISTENCE_MODE: "run"
      ASPIRE_DASHBOARD_DATA_DIRECTORY: "/home/app/dashboard-data"
      # Bind ke 0.0.0.0 di dalam container. Dengan "localhost" endpoint OTLP hanya
      # listen di loopback container, sehingga container lain (jayasakti-api) di
      # network yang sama tidak bisa mengirim telemetri.
      ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL: "http://0.0.0.0:18889"
      ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL: "http://0.0.0.0:18890"
      ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS: "__ANONYMOUS__"
      DASHBOARD__FRONTEND__AUTHMODE: "__FRONTEND_AUTH__"
      DASHBOARD__FRONTEND__BROWSERTOKEN: "${DASHBOARD_BROWSER_TOKEN}"
      DASHBOARD__FRONTEND__PUBLICURL: "https://__DOMAIN__"
      DASHBOARD__FRONTEND__DISABLEWEBSOCKETCOMPRESSION: "true"
      DASHBOARD__OTLP__AUTHMODE: "__OTLP_AUTH__"
      DASHBOARD__OTLP__PRIMARYAPIKEY: "${DASHBOARD_API_KEY}"
      DASHBOARD__API__ENABLED: "true"
      DASHBOARD__API__AUTHMODE: "__API_AUTH__"
      DASHBOARD__API__PRIMARYAPIKEY: "${DASHBOARD_API_KEY}"
    volumes:
      - dashboard-data:/home/app
    ports:
      - "127.0.0.1:__HOST_PORT__:18888"
      - "127.0.0.1:__HOST_OTLP_GRPC_PORT__:18889"
      - "127.0.0.1:__HOST_OTLP_HTTP_PORT__:18890"

volumes:
  dashboard-data:
'@
    $composeYml = Render-Template -Template $composeTemplate -Values @{
        '__IMAGE__'               = $DashboardImage
        '__DOMAIN__'              = $Domain
        '__ANONYMOUS__'           = $anonymous
        '__FRONTEND_AUTH__'       = $frontendAuth
        '__OTLP_AUTH__'           = $otlpAuth
        '__API_AUTH__'            = $apiAuth
        '__HOST_PORT__'           = $HostPort.ToString()
        '__HOST_OTLP_GRPC_PORT__' = $HostOtlpGrpcPort.ToString()
        '__HOST_OTLP_HTTP_PORT__' = $HostOtlpHttpPort.ToString()
    }
    Write-LfFile -Path (Join-Path $Staging 'docker-compose.yml') -Content $composeYml

    # .env menyimpan token browser + API key OTLP (mode 600 di server).
    $envTemplate = @'
DASHBOARD_BROWSER_TOKEN=__BROWSER_TOKEN__
DASHBOARD_API_KEY=__API_KEY__
'@
    $envFile = Render-Template -Template $envTemplate -Values @{
        '__BROWSER_TOKEN__' = $BrowserToken
        '__API_KEY__'       = $OtlpApiKey
    }
    Write-LfFile -Path (Join-Path $Staging '.env') -Content $envFile

    $nginxHttpTemplate = @'
# Bootstrap HTTP untuk verifikasi ACME (dipakai sebelum sertifikat ada)
server {
    listen 80;
    server_name __DOMAIN__;

    location ^~ /.well-known/acme-challenge/ {
        root __ACME_DIR__;
        default_type "text/plain";
    }

    location / {
        return 301 https://$host$request_uri;
    }
}
'@
    $nginxHttpConf = Render-Template -Template $nginxHttpTemplate -Values @{
        '__DOMAIN__'  = $Domain
        '__ACME_DIR__' = $AcmeDir
    }
    Write-LfFile -Path (Join-Path $Staging 'nginx-http.conf') -Content $nginxHttpConf

    $nginxSiteTemplate = @'
# JayaSakti Aspire Dashboard - https://__DOMAIN__
# Map dipakai untuk upgrade header WebSocket (Blazor WebSocket di dashboard).
map $http_upgrade $js_ws_connection_aspire {
    default upgrade;
    ''      close;
}

server {
    listen 80;
    server_name __DOMAIN__;

    location ^~ /.well-known/acme-challenge/ {
        root __ACME_DIR__;
        default_type "text/plain";
    }

    location / {
        return 301 https://$host$request_uri;
    }
}

server {
    listen 443 ssl;
    http2 on;
    server_name __DOMAIN__;

    ssl_certificate /etc/letsencrypt/live/__DOMAIN__/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/__DOMAIN__/privkey.pem;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_session_cache shared:SSL:10m;

    client_max_body_size 20m;

    location / {
        proxy_pass http://127.0.0.1:__HOST_PORT__;
        proxy_http_version 1.1;
        # aaPanel meng-include /www/server/nginx/conf/proxy.conf (proxy_cache
        # cache_one) di blok http. Matikan cache agar halaman dan API dashboard
        # tidak pernah dilayani dari cache lama setelah deploy.
        proxy_cache off;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header X-Forwarded-Host $host;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $js_ws_connection_aspire;
        proxy_buffering off;
        proxy_read_timeout 600s;
        proxy_send_timeout 600s;
    }
}
'@
    $nginxSiteConf = Render-Template -Template $nginxSiteTemplate -Values @{
        '__DOMAIN__'    = $Domain
        '__ACME_DIR__'  = $AcmeDir
        '__HOST_PORT__' = $HostPort.ToString()
    }
    Write-LfFile -Path (Join-Path $Staging 'nginx-site.conf') -Content $nginxSiteConf

    $installTemplate = @'
#!/usr/bin/env bash
set -euo pipefail

# Tampilkan perintah yang gagal supaya penyebabnya langsung kelihatan.
trap 'echo "!! Gagal pada baris ${LINENO}: ${BASH_COMMAND}" >&2' ERR

STAGE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DOMAIN="__DOMAIN__"
REMOTE_DIR="__REMOTE_DIR__"
ACME_DIR="__ACME_DIR__"
NGINX_CONF="__NGINX_CONF__"
NGINX_BIN="__NGINX_BIN__"
HOST_PORT="__HOST_PORT__"
CONTAINER_NAME="jayasakti-aspire-dashboard"
CERT_DIR="/etc/letsencrypt/live/${DOMAIN}"

echo "==> Memeriksa kelengkapan paket deploy..."
for f in docker-compose.yml .env nginx-http.conf nginx-site.conf; do
    if [ ! -f "$STAGE_DIR/$f" ]; then
        echo "Paket deploy tidak lengkap: $STAGE_DIR/$f tidak ditemukan." >&2
        ls -la "$STAGE_DIR" >&2 || true
        exit 1
    fi
done

echo "==> Menyiapkan folder server..."
sudo mkdir -p "$REMOTE_DIR" "$ACME_DIR/.well-known/acme-challenge"
sudo chmod 755 "$ACME_DIR" "$REMOTE_DIR"

echo "==> Menyimpan konfigurasi container..."
sudo cp "$STAGE_DIR/docker-compose.yml" "$REMOTE_DIR/docker-compose.yml"
sudo cp "$STAGE_DIR/.env" "$REMOTE_DIR/.env"
sudo chmod 600 "$REMOTE_DIR/.env"
sudo rm -f "$STAGE_DIR/.env"

echo "==> Menyiapkan hook reload nginx untuk perpanjangan sertifikat..."
sudo mkdir -p /etc/letsencrypt/renewal-hooks/deploy
printf '#!/bin/sh\n%s -t && %s -s reload\n' "$NGINX_BIN" "$NGINX_BIN" | sudo tee /etc/letsencrypt/renewal-hooks/deploy/reload-nginx-jayasakti-aspire.sh >/dev/null
sudo chmod +x /etc/letsencrypt/renewal-hooks/deploy/reload-nginx-jayasakti-aspire.sh

echo "==> Menyiapkan sertifikat SSL untuk ${DOMAIN}..."
if [ ! -f "${CERT_DIR}/fullchain.pem" ]; then
    echo "    Sertifikat belum ada. Memasang konfigurasi HTTP untuk verifikasi ACME..."
    sudo cp "$STAGE_DIR/nginx-http.conf" "$NGINX_CONF"
    sudo "$NGINX_BIN" -t
    sudo "$NGINX_BIN" -s reload

    sudo certbot certonly --webroot -w "$ACME_DIR" -d "$DOMAIN" \
        --non-interactive --agree-tos --register-unsafely-without-email
else
    echo "    Sertifikat sudah ada, memakai yang lama."
fi

echo "==> Mengaktifkan nginx + HTTPS..."
sudo cp "$STAGE_DIR/nginx-site.conf" "$NGINX_CONF"
if ! sudo "$NGINX_BIN" -t; then
    echo "Konfigurasi nginx tidak valid." >&2
    exit 1
fi
sudo "$NGINX_BIN" -s reload

echo "==> Menjalankan container dashboard..."
cd "$REMOTE_DIR"
sudo docker compose pull
sudo docker compose up -d --force-recreate --remove-orphans

echo "==> Menunggu dashboard siap..."
READY=0
for i in $(seq 1 60); do
    # Error koneksi sesaat saat container baru start bukan kegagalan; sembunyikan
    # pesan curl-nya supaya log deploy tidak berisi "Connection reset by peer".
    if curl -fs -o /dev/null --max-time 5 "http://127.0.0.1:${HOST_PORT}/" 2>/dev/null; then
        READY=1
        break
    fi
    sleep 1
done
if [ "$READY" -ne 1 ]; then
    echo "Dashboard belum siap setelah 60 detik. Log container terakhir:" >&2
    sudo docker logs --tail 100 "$CONTAINER_NAME" >&2 || true
    exit 1
fi

echo "==> Memverifikasi login token dashboard..."
TOKEN="$(sudo grep -E '^DASHBOARD_BROWSER_TOKEN=' "$REMOTE_DIR/.env" | head -n1 | cut -d= -f2-)"
if [ -z "$TOKEN" ]; then
    echo "Token browser tidak ditemukan di $REMOTE_DIR/.env" >&2
    exit 1
fi
COOKIE_JAR="$(mktemp)"
AUTH_RESULT="$(curl -sS -L -c "$COOKIE_JAR" -b "$COOKIE_JAR" -o /dev/null --max-time 15 \
    -w '%{http_code} %{url_effective}' \
    "http://127.0.0.1:${HOST_PORT}/login?t=${TOKEN}" 2>/dev/null || true)"
rm -f "$COOKIE_JAR"
AUTH_CODE="${AUTH_RESULT%% *}"
AUTH_URL="${AUTH_RESULT#* }"
# Token yang ditolak juga berakhir dengan HTTP 200 di halaman /login, jadi
# URL akhirnya harus ikut diperiksa (bukan hanya kode HTTP-nya).
if [ "$AUTH_CODE" != "200" ] || printf '%s' "$AUTH_URL" | grep -q '/login'; then
    echo "Login token dashboard ditolak (HTTP ${AUTH_CODE:-000}, berakhir di ${AUTH_URL:-tidak diketahui})." >&2
    sudo docker logs --tail 100 "$CONTAINER_NAME" >&2 || true
    exit 1
fi
echo "    Login token valid."

echo "==> Memeriksa HTTPS..."
# nginx baru saja di-reload, jadi beri beberapa kesempatan sebelum menyerah.
HTTPS_CODE=""
HTTPS_OK=0
for i in $(seq 1 10); do
    HTTPS_CODE="$(curl -sS -o /dev/null --max-time 10 -w '%{http_code}' "https://${DOMAIN}/" 2>/dev/null || true)"
    case "$HTTPS_CODE" in
        200|301|302|303|307|308) HTTPS_OK=1; break ;;
    esac
    sleep 2
done
if [ "$HTTPS_OK" -ne 1 ]; then
    echo "HTTPS https://${DOMAIN}/ tidak bisa diakses (HTTP ${HTTPS_CODE:-000})." >&2
    exit 1
fi
echo "    https://${DOMAIN}/ -> HTTP ${HTTPS_CODE}"

echo "==> Deploy selesai: https://${DOMAIN}"
'@
    $installSh = Render-Template -Template $installTemplate -Values @{
        '__DOMAIN__'     = $Domain
        '__REMOTE_DIR__' = $RemoteDir
        '__ACME_DIR__'   = $AcmeDir
        '__NGINX_CONF__' = $NginxConfPath
        '__NGINX_BIN__'  = $NginxBin
        '__HOST_PORT__'  = $HostPort.ToString()
    }
    Write-LfFile -Path (Join-Path $Staging 'install.sh') -Content $installSh

    # --- 2. Bungkus staging jadi satu file zip ------------------------------
    # Jangan pakai Compress-Archive: di Windows PowerShell 5.1 pemisah path di
    # dalam arsip memakai '\' sehingga 'unzip' di server gagal (exit code 1).
    New-PosixZip -SourceDirectory $Staging -DestinationPath $ZipPath
    if (-not (Test-Path -LiteralPath $ZipPath)) {
        throw "Paket deploy tidak terbentuk: $ZipPath"
    }

    if ($GenerateOnly) {
        Write-Host ''
        Write-Host "Generate-only: paket deploy ada di $TempRoot" -ForegroundColor Cyan
        Write-Host '  docker-compose.yml, .env, nginx-http.conf, nginx-site.conf, install.sh' -ForegroundColor Cyan
        return
    }

    # --- 3. Modul Posh-SSH ---------------------------------------------------
    if (-not (Get-Module -ListAvailable -Name Posh-SSH)) {
        Write-Host '>>> Modul Posh-SSH belum ada. Memasang modul...' -ForegroundColor Yellow
        Install-Module Posh-SSH -Scope CurrentUser -Force -AllowClobber
    }
    Import-Module Posh-SSH -ErrorAction Stop

    # --- 4. Upload via SSH lalu jalankan installer --------------------------
    Write-Host ">>> Menghubungkan ke $User@$Server..." -ForegroundColor Green
    $securePassword = ConvertTo-SecureString $Password -AsPlainText -Force
    $credential = New-Object System.Management.Automation.PSCredential($User, $securePassword)
    $sshSession = New-SSHSession -ComputerName $Server -Credential $credential -AcceptKey -ConnectionTimeout 20
    if (-not $sshSession) { throw 'Koneksi SSH gagal.' }
    $sftpSession = New-SFTPSession -ComputerName $Server -Credential $credential -AcceptKey -ConnectionTimeout 20
    if (-not $sftpSession) { throw 'Koneksi SFTP gagal.' }

    Invoke-Remote -Command "rm -rf '$RemoteTmp' && mkdir -p '$RemoteTmp'"

    Write-Host ">>> Mengunggah paket deploy ($([math]::Round((Get-Item $ZipPath).Length / 1KB, 1)) KB)..." -ForegroundColor Green
    Set-SFTPItem -SessionId $sftpSession.SessionId -Path $ZipPath -Destination $RemoteTmp -Force | Out-Null

    Write-Host '>>> Menjalankan instalasi di server...' -ForegroundColor Green
    # Catatan: 'unzip' mengembalikan exit code 1 untuk warning (mis. nama entri
    # memakai '\') padahal ekstraksi tetap berhasil, sedangkan >= 2 berarti gagal
    # total. Karena itu exit code 1 tidak boleh menghentikan rantai perintah.
    $runSteps = @(
        'set -e'
        "cd '$RemoteTmp'"
        'rm -rf stage'
        'rc=0'
        'unzip -oq jayasakti-aspire.zip -d stage || rc=$?'
        'if [ "$rc" -gt 1 ]; then echo "Gagal mengekstrak jayasakti-aspire.zip (unzip exit $rc)." >&2; exit 1; fi'
        'if [ "$rc" -eq 1 ]; then echo "Peringatan: unzip melaporkan warning (exit 1), ekstraksi tetap dilanjutkan." >&2; fi'
        'test -f stage/docker-compose.yml || { echo "Paket deploy tidak lengkap: stage/docker-compose.yml tidak ada." >&2; exit 1; }'
        'chmod +x stage/install.sh'
        'sudo bash stage/install.sh'
    )
    $runCommand = $runSteps -join ' ; '
    Invoke-Remote -Command $runCommand -Timeout 900 -Step 'install.sh' -Label 'ekstrak paket deploy lalu jalankan install.sh'

    Write-Host ''
    Write-Host "Deploy selesai: https://$Domain" -ForegroundColor Cyan
    if ($AllowAnonymous) {
        Write-Host 'PERINGATAN: anonymous access aktif (dashboard tanpa login).' -ForegroundColor Yellow
    }
    else {
        Write-Host "Login URL : https://$Domain/login?t=$BrowserToken" -ForegroundColor Cyan
    }
    Write-Host "OTLP gRPC : 127.0.0.1:$HostOtlpGrpcPort  (header: x-otlp-api-key)" -ForegroundColor Cyan
    Write-Host "OTLP HTTP : 127.0.0.1:$HostOtlpHttpPort  (header: x-otlp-api-key)" -ForegroundColor Cyan
    Write-Host "API key   : $OtlpApiKey" -ForegroundColor Cyan
}
finally {
    if ($sftpSession) {
        Remove-SFTPSession -SessionId $sftpSession.SessionId -ErrorAction SilentlyContinue | Out-Null
    }
    if ($sshSession) {
        Remove-SSHSession -SessionId $sshSession.SessionId -ErrorAction SilentlyContinue | Out-Null
    }
    if ((Test-Path $TempRoot) -and (-not $GenerateOnly)) {
        Remove-Item $TempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
