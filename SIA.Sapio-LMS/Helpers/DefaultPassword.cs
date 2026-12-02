namespace SIA.Sapio_LMS.Helpers
{
    // Početna (defaultna) lozinka sistema.
    //
    // Koristi se kod kreiranja korisnika i kod admin reseta.
    // Korisnik je nakon toga MORA promijeniti
    // (ApplicationUser.MustChangePassword = true),
    // i ne smije je sam ponovo postaviti.
    public static class DefaultPassword
    {
        public const string Value = "Sarajevo2026!";

        // Poređenje bez obzira na velika/mala slova i razmake,
        // da se ne prođe npr. sa "sarajevo2026!".
        public static bool IsDefault(string? password)
        {
            if (string.IsNullOrWhiteSpace(password))
                return false;

            return string.Equals(
                password.Trim(),
                Value,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
