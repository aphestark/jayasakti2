using System;
using System.ComponentModel.DataAnnotations;


namespace Backend.Models 
{ 
    public class rapi_stok
    {
        [Key]
        public int Id { get; set; }

        public string noref { get; set; }
        public DateTime tgl { get; set; }
        public string kodebrg { get; set; }
        public double masuk { get; set; }
        public double keluar { get; set; }
        public decimal hargabeli { get; set; }
        public decimal nilai { get; set; }
        public string stok0 { get; set; }
    }
}