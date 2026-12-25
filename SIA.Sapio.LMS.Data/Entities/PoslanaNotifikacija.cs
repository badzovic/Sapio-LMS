using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SIA.Sapio.LMS.Data.Entities
{
    // Evidencija poslanih email notifikacija: ista stavka se
    // istom korisniku šalje samo jednom.
    [Table("POSLANE_NOTIFIKACIJE")]
    public class PoslanaNotifikacija
    {
        [Key]
        [Column("ID")]
        public int ID { get; set; }

        [Column("KORISNIK_ID")]
        public int KORISNIK_ID { get; set; }

        [Column("TIP")]
        [MaxLength(50)]
        public string TIP { get; set; } = "";

        // ID testa ili polaganja, zavisno od TIP-a.
        [Column("REFERENCA_ID")]
        public int REFERENCA_ID { get; set; }

        [Column("DATUM_SLANJA")]
        public DateTime DATUM_SLANJA { get; set; }
    }
}
