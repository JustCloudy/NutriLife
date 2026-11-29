# Pregled uporabniških zgodb (US) in pripadajočih datotek

Kratek pregled, kje v projektu se nahajajo posamezne funkcionalnosti ter pripadajoči MSTest testi.

## 1. Avtentikacija in profil
- **US01 (Registracija)** & **US02 (Prijava / odjava)**: `NutriLife/AuthEndpoints.cs` (`AuthService`, `AuthEndpoints`), testi v `tests/NutriLife.Tests/AuthRegisterTest.cs` in `tests/NutriLife.Tests/AuthLoginLogoutTests.cs`.
- **US03 (Urejanje profila)**: `NutriLife/ProfileEndpoints.cs` (`ProfileService`, `ProfileEndpoints`), testi v `tests/NutriLife.Tests/ProfileServiceTests.cs`.

## 2. Cilji, aktivnost, dnevni cilji in teža
- **Prehranski cilj** (`US04` na Kanbanu): `NutriLife/NutritionGoalEndpoints.cs`, testi v `tests/NutriLife.Tests/NutritionGoalServiceTests.cs`.
- **Dnevni cilji kalorij in makrohranil** (`US05` na Kanbanu): `NutriLife/DailyTargetEndpoints.cs`, testi v `tests/NutriLife.Tests/DailyTargetServiceTests.cs`.
- **Stopnja telesne aktivnosti**: `NutriLife/ActivityLevelEndpoints.cs`, testi v `tests/NutriLife.Tests/ActivityLevelServiceTests.cs`.
- **Alergije, intolerance in prehranske omejitve** (`US06` na Kanbanu): `NutriLife/DietaryRestrictionsEndpoints.cs`, testi v `tests/NutriLife.Tests/DietaryRestrictionsServiceTests.cs`.
- **Spremljanje telesne teže** (`US29` na Kanbanu): `NutriLife/WeightEndpoints.cs`, testi v `tests/NutriLife.Tests/WeightServiceTests.cs`.

## 3. Živila, vnos, dnevnik in dnevni seštevek
- **US07 (Ročno iskanje živil)**: `NutriLife/FoodEndpoints.cs` (`FoodService`, `FoodEndpoints`), testi v `tests/NutriLife.Tests/FoodServiceTests.cs`.
- **US08 (Ročni vnos živila in količine)**: `NutriLife/FoodLogEndpoints.cs` (`POST /api/food-log`, `GET /api/food-log`, `DELETE /api/food-log/{id}`), testi v `tests/NutriLife.Tests/FoodLogServiceTests.cs`.
- **US09 (Prehranski dnevnik in obroki)**: `NutriLife/FoodLogEndpoints.cs` (`GET /api/food-log/diary`), testi v `tests/NutriLife.Tests/FoodLogServiceTests.cs`.
- **US10 (Dnevni seštevek hranil)**: `NutriLife/FoodLogEndpoints.cs` (`GET /api/food-log/summary`), testi v `tests/NutriLife.Tests/FoodLogServiceTests.cs`.

## 4. Zagon in registracija
- Vsi servisi in endpoint skupine so registrirani v `NutriLife/Program.cs`.
