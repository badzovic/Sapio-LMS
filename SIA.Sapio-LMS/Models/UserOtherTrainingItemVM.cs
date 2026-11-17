
namespace SIA.Sapio_LMS.Models
{
    public class UserOtherTrainingItemVM
    {
        public int PredmetId { get; set; }

        public string NazivPredmeta { get; set; } = "";

        public bool PredmetAktivan { get; set; }

        // =====================================================
        // HISTORIJA LMS DODJELA I POLAGANJA
        // =====================================================

        public int BrojDodjela { get; set; }

        public int BrojPokusaja { get; set; }

        public DateTime? PosljednjaDodjela { get; set; }

        public DateTime? PosljednjePolaganje { get; set; }

        public decimal? NajboljiProcenat { get; set; }

        public bool ImaPolozenTest { get; set; }

        // =====================================================
        // POSLJEDNJA DODJELA TESTA
        // =====================================================

        public int? LmsDodjelaId { get; set; }

        public int? LmsTestId { get; set; }

        public DateTime? LmsRokZaPolaganje { get; set; }

        public string LmsStatus { get; set; } = "Nema dodijeljenog testa";

        // =====================================================
        // VAŽENJE OBUKE
        // =====================================================

        public int? TrajanjeObukeMjeseci { get; set; }

        public DateTime? DatumPosljednjeUspjesneObuke { get; set; }

        public DateTime? DatumVaziDo { get; set; }

        public int? DanaDoIsteka { get; set; }

        public bool NeogranicenoVazenje { get; set; }

        public string StatusObuke { get; set; } = "Nepoznato";

        // =====================================================
        // RUČNA DODJELA IZ OSTALIH POLAGANJA
        // =====================================================

        public bool PrikaziDugmeDodjele { get; set; }

        public bool MozeRucnaDodjela { get; set; }

        public string? PreporucenaKlasaTesta { get; set; }

        public string? RazlogNemoguceDodjele { get; set; }

        public bool PotrebnaIntervencijaAdmina { get; set; }
    }
}
