namespace SIA.Sapio_LMS.Helpers
{
    // Jedinstveno pravilo za rok polaganja dodijeljenog testa.
    //
    // Važi za SVE vrste dodjele (automatska, opća ručna,
    // dodjela iz V3 / Custom / Ostale matrice):
    //
    // - STICANJE: 1 mjesec od dana dodjele
    // - OBNOVA:   2 mjeseca od dana dodjele
    //
    // Rok obnove je namjerno fiksan i ne veže se za datum
    // isteka obuke.
    public static class RokPolaganjaHelper
    {
        public const string KlasaSticanje = "STICANJE";
        public const string KlasaObnova = "OBNOVA";

        public const int MjeseciSticanje = 1;
        public const int MjeseciObnova = 2;

        public static DateTime IzracunajRok(string? klasaSifra, DateTime datumDodjele)
        {
            var mjeseci = klasaSifra == KlasaObnova
                ? MjeseciObnova
                : MjeseciSticanje;

            return datumDodjele.AddMonths(mjeseci);
        }
    }
}
