using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SIA.Sapio.LMS.Data.Entities
{
    [Table("OSTALE_OBUKE_MATRICA")]
    public class OstalaObukaMatrica
    {
        [Key]
        [Column("ID")]
        public int ID { get; set; }

        [Column("KORISNIK_ID")]
        public int KORISNIK_ID { get; set; }

        [Column("PREDMET_ID")]
        public int PREDMET_ID { get; set; }

        [Column("AKTIVNO")]
        public string AKTIVNO { get; set; } = "N";

        [Column("DATUM_KREIRANJA")]
        public DateTime DATUM_KREIRANJA { get; set; }

        [Column("DATUM_AKTIVACIJE")]
        public DateTime? DATUM_AKTIVACIJE { get; set; }

        [Column("DATUM_DEAKTIVACIJE")]
        public DateTime? DATUM_DEAKTIVACIJE { get; set; }

        [Column("DATUM_IZMJENE")]
        public DateTime? DATUM_IZMJENE { get; set; }

        [Column("KREIRAO_USER_ID")]
        public string? KREIRAO_USER_ID { get; set; }

        [Column("DEAKTIVIRAO_USER_ID")]
        public string? DEAKTIVIRAO_USER_ID { get; set; }

        [Column("NAPOMENA")]
        public string? NAPOMENA { get; set; }

        [ForeignKey(nameof(KORISNIK_ID))]
        public Korisnik? KORISNIK { get; set; }

        [ForeignKey(nameof(PREDMET_ID))]
        public Predmet? PREDMET { get; set; }
    }
}