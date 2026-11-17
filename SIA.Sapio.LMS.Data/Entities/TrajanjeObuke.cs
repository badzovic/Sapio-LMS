using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SIA.Sapio.LMS.Data.Entities
{
    [Table("TRAJANJE_OBUKE")]
    public class TrajanjeObuke
    {
        [Key]
        [Column("ID")]
        public int ID { get; set; }

        [Column("VRIJEDNOST_MJ")]
        public int VRIJEDNOST_MJ { get; set; }

        [Column("NAZIV")]
        public string NAZIV { get; set; } = "";
    }
}