using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;

namespace SIA.Sapio_LMS.Services
{
    // ================================================
    // AUTOMATSKO ARHIVIRANJE ISTEKLIH TESTOVA
    // ================================================
    //
    // Test kojem je prošao period važenja (DATUM_DO)
    // više se ne može dodijeliti, ali je do sada
    // ostajao u statusu ACTIVE.
    //
    // Studenti kojima je test već dodijeljen polažu ga
    // i dalje, do svog individualnog roka dodjele -
    // arhiviranje to ne sprječava.
    //
    // Ovaj job takve testove prebacuje u ARCHIVED,
    // isto kao da ih je instruktor ručno arhivirao.
    //
    // DRAFT testovi se ne diraju - instruktor im
    // još može promijeniti period važenja.
    //
    // Pokušaji koji su u toku (IN_PROGRESS) nisu
    // pogođeni - njih zaključuje ExpiredTestAttemptsJob.
    // ================================================
    public class ExpiredTestsArchiveJob
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<ExpiredTestsArchiveJob> _logger;

        public ExpiredTestsArchiveJob(
            ApplicationDbContext dbContext,
            ILogger<ExpiredTestsArchiveJob> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task RunAsync()
        {
            var now = DateTime.Now;

            // Isti uslov kao na ekranu dodjele i kod
            // pokretanja testa: istekao je kada je
            // DATUM_DO < sada.
            var brojArhiviranih = await _dbContext.TESTOVI
                .Where(x =>
                    x.AKTIVNO == "Y" &&
                    x.STATUS == "ACTIVE" &&
                    x.DATUM_DO < now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.STATUS, "ARCHIVED")
                    .SetProperty(x => x.DATUM_IZMJENE, now));

            if (brojArhiviranih > 0)
            {
                _logger.LogInformation(
                    "Automatski arhivirano isteklih testova: {Broj}",
                    brojArhiviranih);
            }
        }
    }
}
