namespace SIA.Sapio_LMS.Models
{
    public class UserCustomTrainingMatrixItemVM
    {
        public int ID { get; set; }

        public int PredmetId { get; set; }

        public string NazivPredmeta { get; set; } = "";

        public bool PredmetAktivan { get; set; }

        // Dodjela predmeta u Custom matricu
        public DateTime DatumDodjele { get; set; }

        public string? Napomena { get; set; }

        // Početna evidencija koju je unio administrator
        public string PocetnoStanje { get; set; } = "";

        public DateTime? PocetniDatumObuke { get; set; }

        // Trajanje i važenje obuke
        public int? TrajanjeObukeMjeseci { get; set; }

        public DateTime? DatumPosljednjeObuke { get; set; }

        public string? IzvorEvidencije { get; set; }

        public DateTime? DatumVaziDo { get; set; }

        public int? DanaDoIsteka { get; set; }

        public bool NeogranicenoVazenje { get; set; }

        public string StatusObuke { get; set; } = "Nepoznato";

        // LMS testiranje
        public int? LmsDodjelaId { get; set; }

        public int? LmsTestId { get; set; }

        public string LmsStatus { get; set; } = "Nema dodijeljenog testa";

        public DateTime? LmsDatumDodjele { get; set; }

        public DateTime? LmsRokZaPolaganje { get; set; }

        public DateTime? LmsDatumPolaganja { get; set; }

        public int LmsBrojPokusaja { get; set; }

        public decimal? LmsNajboljiProcenat { get; set; }

        // Ručna dodjela testa - samo za administratora
        public bool PrikaziDugmeDodjele { get; set; }

        public bool MozeRucnaDodjela { get; set; }

        public string? PreporucenaKlasaTesta { get; set; }

        public string? RazlogNemoguceDodjele { get; set; }

        public bool PotrebnaIntervencijaAdmina { get; set; }
    }
}