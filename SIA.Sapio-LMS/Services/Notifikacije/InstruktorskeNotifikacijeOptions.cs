namespace SIA.Sapio_LMS.Services.Notifikacije
{
    // Sekcija "InstruktorskeNotifikacije" u appsettings.
    public class InstruktorskeNotifikacijeOptions
    {
        public const string Sekcija = "InstruktorskeNotifikacije";

        public bool Ukljuceno { get; set; }

        // Ako je upisan, SVI mailovi idu samo na ovu adresu i
        // ništa se ne evidentira kao poslano.
        public string? TestniPrimalac { get; set; }

        // Testovi istekli prije ovog datuma se preskaču.
        public DateTime? PocetakPrimjene { get; set; }

        // Javna adresa aplikacije, za linkove u mailu.
        // Bez nje mail nema linkove.
        public string? AplikacijaUrl { get; set; }
    }
}
