namespace SIA.Sapio_LMS.Helpers
{
    // Jedinstveno pravilo za labelu statusa testa,
    // isto na svim ekranima (dodjela, pregled,
    // instruktorska lista i detalji testa).
    //
    // - Obrisan  : AKTIVNO != 'Y'
    // - Draft    : STATUS = DRAFT
    // - Istekao  : prošao DATUM_DO (ACTIVE ili ARCHIVED);
    //              ExpiredTestsArchiveJob takve ACTIVE
    //              testove u roku od sat vremena prebacuje
    //              u ARCHIVED
    // - Arhiviran: instruktor ga je ručno arhivirao
    //              prije isteka perioda važenja
    // - Zakazan  : DATUM_OD još nije nastupio
    // - Aktivan  : može se dodijeliti
    public static class TestStatusHelper
    {
        public const string Obrisan = "Obrisan";
        public const string Draft = "Draft";
        public const string Istekao = "Istekao";
        public const string Arhiviran = "Arhiviran";
        public const string Zakazan = "Zakazan";
        public const string Aktivan = "Aktivan";

        public static string GetStatusPrikaza(
            string? aktivno,
            string? status,
            DateTime? datumOd,
            DateTime? datumDo,
            DateTime now)
        {
            if (aktivno != "Y")
                return Obrisan;

            if (status == "DRAFT")
                return Draft;

            if (datumDo.HasValue && datumDo.Value < now)
                return Istekao;

            if (status != "ACTIVE")
                return Arhiviran;

            if (datumOd.HasValue && datumOd.Value > now)
                return Zakazan;

            return Aktivan;
        }

        // Kraj dana: 23:59:59 izabranog datuma.
        // Cijele sekunde (bez milisekundi) da SQL "datetime"
        // ne bi zaokružio vrijednost na ponoć sljedećeg dana.
        public static DateTime KrajDana(DateTime datum)
        {
            return datum.Date.AddDays(1).AddSeconds(-1);
        }

        // Bootstrap badge klasa za labelu.
        public static string GetBadgeClass(string statusPrikaza)
        {
            return statusPrikaza switch
            {
                Aktivan => "bg-success",
                Istekao => "bg-danger",
                Zakazan => "bg-warning text-dark",
                Draft => "bg-secondary",
                Arhiviran => "bg-dark",
                _ => "bg-secondary"
            };
        }
    }
}
