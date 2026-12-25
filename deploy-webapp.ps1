# ============================================================================
#  deploy-webapp.ps1 - Publish WebApp (Blazor WASM) lalu deploy ke Docker
#                      server + SSL
#
#  Target akhir : https://jayasakti2.edigitalinformatika.my.id
#  Server SSH   : ubuntu@43.173.21.81 (Docker + nginx aaPanel + certbot)
#  Container    : jayasakti-web (127.0.0.1:5200 -> container 80)
#
#  Cara pakai:
#    .\deploy-webapp.ps1
#    .\deploy-webapp.ps1 -ApiBaseUrl 'https://jayasaktiapi.edigitalinformatika.my.id'
#
#  Butuh modul PowerShell: Posh-SSH (SSH + upload SFTP).
# ============================================================================

[CmdletBinding()]
param(
    [string]$Server = '43.173.21.81',
    [string]$User = 'ubuntu',
    [string]$Password = 'srikuning38@@',
    [string]$Domain = 'jayasakti2.edigitalinformatika.my.id',
    [string]$ApiBaseUrl = 'https://jayasaktiapi.edigitalinformatika.my.id',
    [string]$Configuration = 'Release',
    [string]$RemoteDir = '/opt/jayasakti/web',
    [int]$HostPort = 5200
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$ProjectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$WebAppProject = Join-Path $ProjectDir 'WebApp\WebApp.csproj'

$AcmeDir = '/opt/jayasakti/acme'
$NginxBin = '/www/server/nginx/sbin/nginx'
$NginxConfPath = "/www/server/panel/vhost/nginx/$Domain.conf"
$RemoteTmp = '/tmp/jayasakti-web-deploy'
$TempRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'jayasakti-deploy-web'
$Staging = Join-Path $TempRoot 'stage'
$ZipPath = Join-Path $TempRoot 'jayasakti-web.zip'

function Write-LfFile {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Content
    )
    $normalized = $Content -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText($Path, $normalized, (New-Object System.Text.UTF8Encoding($false)))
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

function Assert-Tool {
    param([string]$Name, [string]$Hint)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        Write-Error "$Name tidak ditemukan. $Hint"
        exit 1
    }
}

function Invoke-Remote {
    param(
        [Parameter(Mandatory)][string]$Command,
        [int]$Timeout = 900,
        [string]$Step = ''
    )
    Write-Host "    > $Command" -ForegroundColor DarkGray
    $result = Invoke-SSHCommand -SessionId $script:sshSession.SessionId -Command $Command -Timeout $Timeout
    if ($result.Output) { $result.Output | ForEach-Object { Write-Host "    $_" } }
    if ($result.Error) { $result.Error | ForEach-Object { Write-Host "    $_" -ForegroundColor Yellow } }
    if ($result.ExitStatus -ne 0) {
        # Sertakan potongan output terakhir supaya penyebab kegagalan terlihat.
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

if (-not (Test-Path $WebAppProject)) {
    Write-Error "Project WebApp tidak ditemukan: $WebAppProject"
    exit 1
}

Assert-Tool dotnet 'Pastikan .NET SDK sudah terinstall.'

try {
    # --- 1. Modul Posh-SSH ---------------------------------------------------
    if (-not (Get-Module -ListAvailable -Name Posh-SSH)) {
        Write-Host '>>> Modul Posh-SSH belum ada. Memasang modul...' -ForegroundColor Yellow
        Install-Module Posh-SSH -Scope CurrentUser -Force -AllowClobber
    }
    Import-Module Posh-SSH -ErrorAction Stop

    # --- 2. Publish WebApp secara lokal -------------------------------------
    if (Test-Path $TempRoot) { Remove-Item $TempRoot -Recurse -Force }
    $appDir = Join-Path $Staging 'app'
    New-Item -ItemType Directory -Path $appDir -Force | Out-Null

    Write-Host ">>> Publish WebApp ($Configuration)..." -ForegroundColor Green
    & dotnet publish $WebAppProject -c $Configuration -o $appDir --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish gagal (exit code $LASTEXITCODE)." }

    $wwwrootDir = Join-Path $appDir 'wwwroot'
    $settingsPath = Join-Path $wwwrootDir 'appsettings.json'
    if (-not (Test-Path (Join-Path $wwwrootDir 'index.html'))) {
        throw "Hasil publish tidak berisi wwwroot/index.html: $wwwrootDir"
    }
    if (-not (Test-Path $settingsPath)) {
        throw "Hasil publish tidak berisi wwwroot/appsettings.json: $settingsPath"
    }

    # Tentukan alamat API produksi yang dipakai browser.
    # appsettings.json berisi default, sedangkan appsettings.Production.json
    # menimpanya saat rilis (Blazor WASM memakai environment Production).
    foreach ($settingsName in @('appsettings.json', 'appsettings.Production.json')) {
        $targetSettingsPath = Join-Path $wwwrootDir $settingsName
        if (-not (Test-Path $targetSettingsPath)) { continue }

        $settings = Get-Content -Path $targetSettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($null -eq $settings.PSObject.Properties['Api']) {
            $settings | Add-Member -MemberType NoteProperty -Name 'Api' -Value ([pscustomobject]@{ BaseUrl = $ApiBaseUrl })
        }
        elseif ($null -eq $settings.Api.PSObject.Properties['BaseUrl']) {
            $settings.Api | Add-Member -MemberType NoteProperty -Name 'BaseUrl' -Value $ApiBaseUrl
        }
        else {
            $settings.Api.BaseUrl = $ApiBaseUrl
        }
        Write-LfFile -Path $targetSettingsPath -Content ($settings | ConvertTo-Json -Depth 10)
        foreach ($precompressed in @("$targetSettingsPath.br", "$targetSettingsPath.gz")) {
            if (Test-Path $precompressed) { Remove-Item $precompressed -Force }
        }
    }

    # Stylesheet tidak diberi fingerprint oleh publish, jadi tambahkan ?v=<hash>
    # ke URL-nya. Browser yang masih menyimpan CSS lama (dari deploy sebelumnya
    # yang memakai max-age) akan langsung memakai URL baru tanpa perlu hard refresh.
    $indexPath = Join-Path $wwwrootDir 'index.html'
    $indexHtml = [System.IO.File]::ReadAllText($indexPath)
    foreach ($cssTarget in @(
            @{ Href = 'css/app.css'; File = (Join-Path $wwwrootDir 'css\app.css') },
            @{ Href = '_content/Syncfusion.Blazor.Themes/bootstrap5.css'; File = (Join-Path $wwwrootDir '_content\Syncfusion.Blazor.Themes\bootstrap5.css') }
        )) {
        if (-not (Test-Path -LiteralPath $cssTarget.File)) { continue }
        $cssHash = (Get-FileHash -LiteralPath $cssTarget.File -Algorithm SHA256).Hash.Substring(0, 10).ToLowerInvariant()
        $indexHtml = $indexHtml.Replace("href=`"$($cssTarget.Href)`"", "href=`"$($cssTarget.Href)?v=$cssHash`"")
    }
    [System.IO.File]::WriteAllText($indexPath, $indexHtml, (New-Object System.Text.UTF8Encoding($false)))
    foreach ($precompressed in @("$indexPath.br", "$indexPath.gz")) {
        if (Test-Path $precompressed) { Remove-Item $precompressed -Force }
    }

    # --- 3. File deploy: docker-compose.yml, nginx, install.sh ---------------
    $composeYml = @'
name: jayasakti-web

services:
  web:
    image: nginx:alpine
    container_name: jayasakti-web
    restart: unless-stopped
    volumes:
      - ./app/wwwroot:/usr/share/nginx/html:ro
      - ./nginx.conf:/etc/nginx/conf.d/default.conf:ro
    ports:
      - "127.0.0.1:__HOST_PORT__:80"
'@.Replace('__HOST_PORT__', $HostPort.ToString())
    Write-LfFile -Path (Join-Path $Staging 'docker-compose.yml') -Content $composeYml

    $containerNginxConf = @'
server {
    listen 80;
    server_name _;
    root /usr/share/nginx/html;
    index index.html;

    gzip on;
    gzip_types application/wasm application/javascript text/css application/json application/octet-stream;

    location / {
        try_files $uri $uri/ /index.html;
    }

    location = /index.html {
        add_header Cache-Control "no-cache";
    }

    location ~* \.wasm$ {
        default_type application/wasm;
        try_files $uri =404;
        expires 7d;
    }

    # File .js/.css/.json di sini namanya tidak ber-fingerprint (mis. css/app.css,
    # _content/Syncfusion.../*.css, appsettings.json), jadi jangan beri max-age
    # panjang: setelah deploy file berubah tetapi browser/proxy masih memakai
    # versi lama sampai cache kedaluwarsa. no-cache = selalu revalidasi via ETag.
    location ~* \.(dll|dat|blat|pdb|json|js|css)$ {
        try_files $uri =404;
        add_header Cache-Control "no-cache";
    }
}
'@
    Write-LfFile -Path (Join-Path $Staging 'nginx.conf') -Content $containerNginxConf

    $nginxHttpConf = @'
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
'@.Replace('__DOMAIN__', $Domain).Replace('__ACME_DIR__', $AcmeDir)
    Write-LfFile -Path (Join-Path $Staging 'nginx-http.conf') -Content $nginxHttpConf

    $nginxSiteConf = @'
# JayaSakti WebApp - https://__DOMAIN__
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

    location / {
        proxy_pass http://127.0.0.1:__HOST_PORT__;
        proxy_http_version 1.1;
        # aaPanel meng-include /www/server/nginx/conf/proxy.conf di blok http yang
        # berisi 'proxy_cache cache_one;'. Tanpa baris ini, respons statis dari
        # container (css/js/json dengan max-age) ikut di-cache di nginx host
        # sehingga setelah deploy browser tetap menerima CSS lama sementara
        # index.html (no-cache) sudah baru -> tampilan kacau. Matikan cache di
        # lokasi ini agar deploy selalu langsung terlihat.
        proxy_cache off;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
'@.Replace('__DOMAIN__', $Domain).Replace('__ACME_DIR__', $AcmeDir).Replace('__HOST_PORT__', $HostPort.ToString())
    Write-LfFile -Path (Join-Path $Staging 'nginx-site.conf') -Content $nginxSiteConf

    $installSh = @'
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
CONTAINER_NAME="jayasakti-web"
CERT_DIR="/etc/letsencrypt/live/${DOMAIN}"

echo "==> Memeriksa kelengkapan paket deploy..."
if [ ! -f "$STAGE_DIR/app/wwwroot/index.html" ]; then
    echo "Paket deploy tidak lengkap: $STAGE_DIR/app/wwwroot/index.html tidak ditemukan." >&2
    ls -la "$STAGE_DIR" "$STAGE_DIR/app" >&2 || true
    exit 1
fi
if [ ! -f "$STAGE_DIR/docker-compose.yml" ]; then
    echo "Paket deploy tidak lengkap: $STAGE_DIR/docker-compose.yml tidak ditemukan." >&2
    exit 1
fi

echo "==> Menyiapkan folder server..."
sudo mkdir -p "$REMOTE_DIR/logs" "$ACME_DIR/.well-known/acme-challenge"
sudo chmod 755 "$ACME_DIR" "$REMOTE_DIR"

echo "==> Menghentikan container lama (jika ada)..."
if [ -f "$REMOTE_DIR/docker-compose.yml" ]; then
    (cd "$REMOTE_DIR" && sudo docker compose stop) || true
fi

echo "==> Menyalin hasil publish..."
sudo rm -rf "$REMOTE_DIR/app.new"
sudo cp -a "$STAGE_DIR/app" "$REMOTE_DIR/app.new"
if [ -d "$REMOTE_DIR/app" ]; then
    sudo rm -rf "$REMOTE_DIR/app.prev"
    sudo mv "$REMOTE_DIR/app" "$REMOTE_DIR/app.prev"
fi
sudo mv "$REMOTE_DIR/app.new" "$REMOTE_DIR/app"
sudo cp "$STAGE_DIR/docker-compose.yml" "$REMOTE_DIR/docker-compose.yml"
sudo cp "$STAGE_DIR/nginx.conf" "$REMOTE_DIR/nginx.conf"

echo "==> Menyiapkan hook reload nginx untuk perpanjangan sertifikat..."
sudo mkdir -p /etc/letsencrypt/renewal-hooks/deploy
printf '#!/bin/sh\n%s -t && %s -s reload\n' "$NGINX_BIN" "$NGINX_BIN" | sudo tee /etc/letsencrypt/renewal-hooks/deploy/reload-nginx-jayasakti.sh >/dev/null
sudo chmod +x /etc/letsencrypt/renewal-hooks/deploy/reload-nginx-jayasakti.sh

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

echo "==> Menjalankan container Docker..."
cd "$REMOTE_DIR"
sudo docker compose pull
sudo docker compose up -d --force-recreate --remove-orphans

echo "==> Menunggu aplikasi siap..."
READY=0
for i in $(seq 1 40); do
    if curl -fsS -o /dev/null "http://127.0.0.1:${HOST_PORT}/"; then
        READY=1
        break
    fi
    sleep 1
done
if [ "$READY" -ne 1 ]; then
    echo "Aplikasi belum siap setelah 40 detik. Log container terakhir:" >&2
    sudo docker logs --tail 80 "$CONTAINER_NAME" >&2 || true
    exit 1
fi

echo "==> Deploy selesai: https://${DOMAIN}"
'@.Replace('__DOMAIN__', $Domain).Replace('__REMOTE_DIR__', $RemoteDir).Replace('__ACME_DIR__', $AcmeDir).Replace('__NGINX_CONF__', $NginxConfPath).Replace('__NGINX_BIN__', $NginxBin).Replace('__HOST_PORT__', $HostPort.ToString())
    Write-LfFile -Path (Join-Path $Staging 'install.sh') -Content $installSh

    # --- 4. Bungkus staging jadi satu file zip ------------------------------
    # Jangan pakai Compress-Archive: di Windows PowerShell 5.1 pemisah path di
    # dalam arsip memakai '\' sehingga 'unzip' di server gagal (exit code 1).
    New-PosixZip -SourceDirectory $Staging -DestinationPath $ZipPath
    if (-not (Test-Path -LiteralPath $ZipPath)) {
        throw "Paket deploy tidak terbentuk: $ZipPath"
    }

    # --- 5. Upload via SSH lalu jalankan installer --------------------------
    Write-Host ">>> Menghubungkan ke $User@$Server..." -ForegroundColor Green
    $securePassword = ConvertTo-SecureString $Password -AsPlainText -Force
    $credential = New-Object System.Management.Automation.PSCredential($User, $securePassword)
    $sshSession = New-SSHSession -ComputerName $Server -Credential $credential -AcceptKey -ConnectionTimeout 20
    if (-not $sshSession) { throw 'Koneksi SSH gagal.' }
    $sftpSession = New-SFTPSession -ComputerName $Server -Credential $credential -AcceptKey -ConnectionTimeout 20
    if (-not $sftpSession) { throw 'Koneksi SFTP gagal.' }

    Invoke-Remote -Command "rm -rf '$RemoteTmp' && mkdir -p '$RemoteTmp'"

    Write-Host ">>> Mengunggah paket deploy ($([math]::Round((Get-Item $ZipPath).Length / 1MB, 1)) MB)..." -ForegroundColor Green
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
        'unzip -oq jayasakti-web.zip -d stage || rc=$?'
        'if [ "$rc" -gt 1 ]; then echo "Gagal mengekstrak jayasakti-web.zip (unzip exit $rc)." >&2; exit 1; fi'
        'if [ "$rc" -eq 1 ]; then echo "Peringatan: unzip melaporkan warning (exit 1), ekstraksi tetap dilanjutkan." >&2; fi'
        'test -f stage/app/wwwroot/index.html || { echo "Paket deploy tidak lengkap: stage/app/wwwroot/index.html tidak ada." >&2; exit 1; }'
        'chmod +x stage/install.sh'
        'sudo bash stage/install.sh'
    )
    $runCommand = $runSteps -join ' ; '
    Invoke-Remote -Command $runCommand -Timeout 900 -Step 'install.sh'

    Write-Host ''
    Write-Host "Deploy selesai: https://$Domain" -ForegroundColor Cyan
}
finally {
    if ($sftpSession) {
        Remove-SFTPSession -SessionId $sftpSession.SessionId -ErrorAction SilentlyContinue | Out-Null
    }
    if ($sshSession) {
        Remove-SSHSession -SessionId $sshSession.SessionId -ErrorAction SilentlyContinue | Out-Null
    }
    if (Test-Path $TempRoot) { Remove-Item $TempRoot -Recurse -Force -ErrorAction SilentlyContinue }
}
