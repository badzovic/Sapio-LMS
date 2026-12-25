-- Evidencija poslanih email notifikacija.
-- Pokrenuti jednom, prije ukljucivanja notifikacija.

IF OBJECT_ID('dbo.POSLANE_NOTIFIKACIJE', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.POSLANE_NOTIFIKACIJE
    (
        ID           INT IDENTITY(1,1) NOT NULL,
        KORISNIK_ID  INT               NOT NULL,
        TIP          VARCHAR(50)       NOT NULL,
        REFERENCA_ID INT               NOT NULL,
        DATUM_SLANJA DATETIME2(0)      NOT NULL,

        CONSTRAINT PK_POSLANE_NOTIFIKACIJE PRIMARY KEY (ID),

        CONSTRAINT FK_POSLANE_NOTIFIKACIJE_KORISNICI
            FOREIGN KEY (KORISNIK_ID) REFERENCES dbo.KORISNICI (ID),

        CONSTRAINT UQ_POSLANE_NOTIFIKACIJE
            UNIQUE (KORISNIK_ID, TIP, REFERENCA_ID)
    );
END

-- Povratak na staro:
-- DROP TABLE dbo.POSLANE_NOTIFIKACIJE;
