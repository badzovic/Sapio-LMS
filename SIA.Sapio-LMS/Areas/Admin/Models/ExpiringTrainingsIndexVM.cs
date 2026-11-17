
namespace SIA.Sapio_LMS.Areas.Admin.Models
{
    public class ExpiringTrainingsIndexVM
    {
        public string AktivniTab { get; set; } = "v3";

        public string? Search { get; set; }

        public string? V3Greska { get; set; }

        public string? CustomGreska { get; set; }

        public string? OstalaGreska { get; set; }


        public List<ExpiringTrainingUserVM> V3Korisnici { get; set; }
            = new();

        public List<ExpiringTrainingUserVM> CustomKorisnici { get; set; }
            = new();

        public List<ExpiringTrainingUserVM> OstalaPolaganjaKorisnici { get; set; }
            = new();
    }

    public class ExpiringTrainingUserVM
    {
        public int KorisnikId { get; set; }

        // Identity ID za otvaranje Admin profila.
        public string? UserId { get; set; }

        public string Ime { get; set; } = "";

        public string Prezime { get; set; } = "";

        public string ImePrezime =>
            $"{Ime} {Prezime}".Trim();

        public int BrojIsteklih { get; set; }

        public int BrojUskoroIstice { get; set; }

        public int BrojBezEvidencije { get; set; }

        public int BrojSpornih =>
            BrojIsteklih +
            BrojUskoroIstice +
            BrojBezEvidencije;
    }
}
