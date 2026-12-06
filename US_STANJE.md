# Stanje uporabniških zgodb (US01–US38)

Primerjava kanbana z repozitorijem `NutriLife-main`. Na kanbanu je 38 zgodb.

| Stanje | Število |
| --- | --- |
| Narejeno pred to spremembo | 30 |
| Delno narejeno, zdaj dopolnjeno | 2 (US12, US18) |
| Manjkalo, zdaj nova koda | 6 (US16, US19, US21, US25, US26, US36) |

## Kje je katera zgodba

| US | Kanban | Datoteka v repozitoriju | Stanje |
| --- | --- | --- | --- |
| US01 | Registracija | `AuthEndpoints.cs` | narejeno |
| US02 | Prijava in odjava | `AuthEndpoints.cs` | narejeno |
| US03 | Urejanje profila | `ProfileEndpoints.cs` | narejeno |
| US04 | Prehranski cilj | `NutritionGoalEndpoints.cs` (+ star `/api/users/{id}/goal`) | narejeno |
| US05 | Dnevni cilji kalorij in makrohranil | `DailyTargetEndpoints.cs` | narejeno |
| US06 | Alergije in omejitve | `DietaryRestrictionsEndpoints.cs` | narejeno |
| US07 | Ročno iskanje živil | `FoodEndpoints.cs` | narejeno |
| US08 | Ročni vnos živila in količine | `FoodLogEndpoints.cs` | narejeno |
| US09 | Prehranski dnevnik in obroki | `FoodLogEndpoints.cs` (`/diary`) | narejeno |
| US10 | Dnevni seštevek hranil | `FoodLogEndpoints.cs` (`/summary`) | narejeno |
| US11 | Preostale kalorije in hranila | `FoodLogEndpoints.cs` (`/summary` → `targets.remaining*`), star `/remaining-nutrition` | narejeno |
| US12 | Pregled preteklih dni | `FoodHistoryEndpoints.cs` | **dopolnjeno** (prej le en dan naenkrat) |
| US13 | Pregled receptov | `Features/NutriLifeEndpoints.cs` | narejeno |
| US14 | Iskanje in filtriranje receptov | `Features/NutriLifeEndpoints.cs` | narejeno |
| US15 | Podrobnosti recepta | `Features/NutriLifeEndpoints.cs` | narejeno (brez navodil po korakih) |
| US16 | Priporočanje receptov | `RecipeDiscoveryEndpoints.cs` | **nova koda** |
| US17 | Priljubljeni recepti | `Features/NutriLifeEndpoints.cs` | narejeno |
| US18 | Sestavine doma in primerni recepti | `RecipeDiscoveryEndpoints.cs` | **dopolnjeno** (prej filter po eni sestavini) |
| US19 | Načrtovanje obrokov | `MealPlanEndpoints.cs` | **nova koda** |
| US20 | Nakupovalni seznam | `ShoppingEndpoints.cs` | narejeno |
| US21 | Povezava recepta z nakupovalnim seznamom | `RecipeShoppingEndpoints.cs` | **nova koda** |
| US22 | Beleženje aktivnosti in korakov | `ActivityLogEndpoints.cs` | narejeno |
| US23 | Ocena porabe kalorij pri aktivnosti | `ActivityCalorieEndpoints.cs` | narejeno |
| US24 | Cilj korakov in napredek | `StepEndpoints.cs` | narejeno |
| US25 | Razmerje zaužitih in porabljenih kalorij | `EnergyBalanceEndpoints.cs` | **nova koda** |
| US26 | Cene in akcijske ponudbe | `PriceEndpoints.cs` | **nova koda** (testni podatki) |
| US27 | Dnevni opomniki | `ReminderEndpoints.cs` | narejeno |
| US28 | Hranilne vrednosti izdelka | `FoodNutritionEndpoints.cs` | narejeno |
| US29 | Spremljanje telesne teže | `WeightEndpoints.cs` | narejeno |
| US30 | Hranilne vrednosti recepta | `Features/NutriLifeEndpoints.cs` (`/nutrition`) | narejeno |
| US31 | Vnos osebnih podatkov | `ProfileEndpoints.cs` | narejeno (isto kot US03) |
| US32 | Izbira prehranskega cilja | `NutritionGoalEndpoints.cs` | narejeno (isto kot US04) |
| US33 | Izbira stopnje telesne aktivnosti | `ActivityLevelEndpoints.cs` | narejeno |
| US34 | Prikaz kalorij in hranil izdelka | `FoodNutritionEndpoints.cs`, `/api/products/{id}` | narejeno (isto kot US28) |
| US35 | Samodejni izračun dnevnega vnosa kalorij | `FoodLogEndpoints.cs` (`/summary`) | narejeno (isto kot US10) |
| US36 | Hranilne vrednosti celotnega načrta obrokov | `MealPlanEndpoints.cs` (`/nutrition`) | **nova koda** |
| US37 | Zgodovina telesnih aktivnosti | `ActivityLogEndpoints.cs` (`/history`) | narejeno |
| US38 | Dnevni vnos vode | `WaterEndpoints.cs` | narejeno |

## Novi endpointi

Vsi razen `/api/recipes/by-ingredients` in `/api/prices/products|offers` zahtevajo `Authorization: Bearer <token>`.

| Metoda | Pot | US |
| --- | --- | --- |
| GET | `/api/food-log/history?from=&to=&includeEntries=&newestFirst=` | US12 |
| GET | `/api/recipes/recommended?goal=&limit=` | US16 |
| POST | `/api/recipes/by-ingredients` `{ "ingredients": ["banana","ovseni"], "maxMissing": 1 }` | US18 |
| POST / GET | `/api/meal-plan` `{ "date", "mealType", "recipeId", "servings" }` / `?from=&to=` | US19 |
| PUT / DELETE | `/api/meal-plan/{id}` | US19 |
| GET | `/api/meal-plan/nutrition?from=&to=` | US36 |
| POST | `/api/shopping/from-recipe` `{ "recipeId", "servings" }` | US21 |
| POST | `/api/shopping/from-meal-plan?from=&to=` | US21 |
| GET | `/api/energy-balance/{date}` in `/api/energy-balance?from=&to=` | US25 |
| GET | `/api/prices/products`, `/api/prices/products/{productId}` | US26 |
| GET | `/api/prices/offers?date=` | US26 |
| GET | `/api/prices/shopping-list` | US26 |

## Spremenjene obstoječe datoteke

- `Program.cs`: registracija novih servisov in endpointov.
- `ShoppingEndpoints.cs`: `RecipeId` je zdaj `string?` namesto `Guid?`, ker imajo recepti ID-je kot `"overnight-oats"`.

## Opombe

- Recepti in izdelki za US16/18/19/21/26/36 se berejo iz `NutriLifeStore` (2 vzorčna recepta), ker drugega kataloga receptov v projektu ni.
- Testi novih servisov so v `tests/NutriLife.Tests/` (`*ServiceTests.cs`). Ta projekt ni v `NutriLife.slnx`, zato ga GitHub Actions ne poganja.
