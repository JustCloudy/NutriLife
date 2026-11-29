# NutriLife API

ASP.NET Core API prototype for the eight selected user stories. The API uses seeded sample products and recipes so the nutrition, recipe, and search features can be tried immediately.

## Run locally

```sh
dotnet run --project NutriLife.Api.csproj
```

By default the API stores goals, daily targets, food intake, and favorites in `data/nutrilife.json` under the application directory. Set `Data__FilePath` to choose another file. In Docker, mount a named volume at `/app/data` to retain this prototype data when replacing the container.

## Endpoints

| Method | Route | Purpose |
| --- | --- | --- |
| `GET` | `/weatherforecast` | ASP.NET Core starter example that returns five sample forecasts |
| `GET` | `/api/products` | List sample products and nutrition per 100 g |
| `GET` | `/api/products/{id}` | Show one product's calories and macros |
| `PUT` / `GET` | `/api/users/{userId}/goal` | Set or view a dietary goal (`LoseWeight`, `MaintainWeight`, `GainMuscle`) |
| `GET` | `/api/recipes?q=&ingredient=&restriction=` | List and filter recipes |
| `GET` | `/api/recipes/{id}` | Show recipe details and ingredients |
| `GET` | `/api/recipes/{id}/nutrition?servings=1` | Calculate nutrition per serving and for the selected servings |
| `PUT` / `DELETE` / `GET` | `/api/users/{userId}/favorites/{recipeId}` and `/api/users/{userId}/favorites` | Manage and list favorite recipes |
| `PUT` | `/api/users/{userId}/daily-target` | Set daily calorie and macro targets used by the remaining-nutrition view |
| `POST` | `/api/users/{userId}/intake` | Record a product and amount consumed on a date |
| `GET` | `/api/users/{userId}/remaining-nutrition?date=YYYY-MM-DD` | Compare the day's recorded intake with its target |

Nutrition values are sample data for a school prototype, not dietary or medical advice. The API identifies users by the route parameter and does not include authentication; do not expose it as a production service.

The OpenAPI document is available at `/openapi/v1.json` in the Development environment.

## Tests and coverage

```sh
dotnet test NutriLife.slnx
```

The test project uses MSTest and Coverlet. GitHub Actions runs the tests on every push and pull request, requires 100% line coverage for the API code (excluding generated OpenAPI source), and publishes the TRX test report.
