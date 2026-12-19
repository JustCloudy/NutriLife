# Testiranje projekta NutriLife

## Struktura testov

Vsi testi so v enem MSTest projektu `NutriLife.Api.Tests`, razvrščeni po področjih:

```
NutriLife.Api.Tests/
├── Helpers/            pomožni razredi (testni strežnik, HTTP pomočnik, testni podatki)
├── Unit/               unit testi servisov in validacij (brez HTTP)
│   ├── Auth/           registracija, prijava, odjava (US01, US02)
│   ├── Profile/        profil, stopnja aktivnosti, prehranske omejitve (US03, US06, US31, US33)
│   ├── Goals/          prehranski cilj in dnevni cilji (US04, US05, US32)
│   ├── Food/           katalog živil, dnevnik, pretekli dnevi (US07–US12)
│   ├── Activity/       aktivnosti, kalorije, koraki, razmerje kalorij (US22–US25, US37)
│   ├── Tracking/       voda, teža, opomniki (US27, US29, US38)
│   ├── Recipes/        priporočila, sestavine doma, načrt obrokov (US16, US18, US19, US36)
│   └── Shopping/       nakupovalni seznam, recept na seznam, cene (US20, US21, US26)
└── Integration/        integracijski testi endpointov prek HTTP (WebApplicationFactory)
    ├── Auth/           prijava in preverjanje, da vsak zaščiten endpoint brez žetona vrne 401
    ├── Profile/ Goals/ Food/ Activity/ Tracking/ Recipes/ Shopping/
    ├── Features/       prvotne funkcije (izdelki, recepti, priljubljeni)
    └── General/        splošni testi vseh poti
```

Pravila:

- vsak razred s testi ima atribut `[TestClass]`, vsaka testna metoda pa `[TestMethod]`;
- vsaka testna metoda se začne s `Test_` in ima komentar `/// <summary>`, ki pove, kaj preverja;
- unit testi kličejo servise neposredno, integracijski testi pa endpointe prek testnega strežnika.

## Zagon testov

V Visual Studiu: **Test → Run All Tests** (Ctrl+R, A). Rezultati so v oknu **Test Explorer**.

V terminalu (v mapi, kjer je `NutriLife.slnx`):

```powershell
dotnet test NutriLife.slnx
```

## Pokritost kode

```powershell
powershell -ExecutionPolicy Bypass -File .\coverage.ps1
```

Skripta izpiše pokritost vrstic in seznam vrstic, ki še niso pokrite. Samodejno generirana koda OpenAPI je izvzeta.

## GitHub Actions

Workflow `.github/workflows/docker-publish-hal.yml` se zažene ob vsakem pushu in pull requestu:

1. **Unit testi in pokritost kode**: požene vse teste, zahteva 100 % pokritost vrstic, objavi poročilo `dorny/test-reporter` (zavihek **Checks**) in povzetek pokritosti (stran zagona, **Summary**).
2. **Docker slika in objava na Azure**: samo ob pushu na `main` in samo, če so testi uspešni.
