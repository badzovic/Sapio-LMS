using System.ComponentModel.DataAnnotations;

namespace SIA.Sapio_LMS.Models
{
    // Podaci za stranicu "Moj profil".
    public class UserProfileVM
    {
        public string ImePrezime { get; set; } = "";
        public string? Email { get; set; }
        public string? KorisnickoIme { get; set; }
        public string? Kompanija { get; set; }
        public string? TipKorisnika { get; set; }
        public List<string> Uloge { get; set; } = new();
        public DateTime? DatumKreiranja { get; set; }

        public ChangePasswordVM PromjenaLozinke { get; set; } = new();
    }

    public class ChangePasswordVM
    {
        [Required(ErrorMessage = "Trenutna lozinka je obavezna.")]
        [DataType(DataType.Password)]
        public string TrenutnaLozinka { get; set; } = "";

        [Required(ErrorMessage = "Nova lozinka je obavezna.")]
        [DataType(DataType.Password)]
        public string NovaLozinka { get; set; } = "";

        [Required(ErrorMessage = "Potvrda nove lozinke je obavezna.")]
        [DataType(DataType.Password)]
        public string PotvrdaLozinke { get; set; } = "";
    }
}
