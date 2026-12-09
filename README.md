# MotoBuddy.ba

MotoBuddy.ba helps motorcycle riders plan routes, organize group rides, and discover routes recommended for them. The project includes a Flutter rider app, a Flutter administration app, and an ASP.NET Core API.

- **Rider app** — Plan routes on a map, import or export GPX files, join group rides, message other riders, and report road conditions.
- **Administration app** — Manage riders, routes, ride categories, moderation and support tickets. View analytics, export reports, and manage recommendation models.
- **Backend** — SQL Server stores application data. An independent worker consumes RabbitMQ jobs and trains the recommendation model with ML.NET.

## Start the backend

1. Copy `.env.example` to `.env`.
2. Set `MOTOBUDDY_SQL_PASSWORD`, `MOTOBUDDY_JWT_KEY`, and `MOTOBUDDY_RABBIT_PASSWORD`. Use a SQL Server password that meets its complexity requirements and a JWT signing key of at least 32 bytes.
3. Set `MOTOBUDDY_ROUTING_URL` to an OSRM endpoint reachable from Docker to enable road routing.
4. Start the services.

```bash
docker compose up --build -d --wait
```

The API applies database migrations at startup. Swagger is available at [localhost:5130/swagger](http://localhost:5130/swagger), and the local email inbox for password recovery is at [localhost:8025](http://localhost:8025).

### Demo accounts

The local Compose stack seeds these accounts and sample data when `MOTOBUDDY_EVALUATION_SEED=true`.

| App | Username | Password |
| --- | --- | --- |
| Rider | `mobile` | `test` |
| Administration | `desktop` | `test` |

For a fresh database without demo accounts, set `MOTOBUDDY_EVALUATION_SEED=false` and configure `MOTOBUDDY_ADMIN_EMAIL` and `MOTOBUDDY_ADMIN_PASSWORD` before startup.

## Run the apps

The published build archive contains the Android APK and the Windows administration app. Start the backend first, then install the APK in the Android Emulator or extract the full Windows release directory and run `motobuddy_admin.exe`. [GitHub Releases](https://github.com/halilovicali/motobuddy.ba-rs2/releases)

To run from source, use Flutter 3.50 or later. The Windows desktop build also requires Visual Studio with the **Desktop development with C++** workload.

**Rider app in the Android Emulator**

```bash
cd ui/motobuddy_rider
flutter pub get
flutter run -d <emulator-id> --dart-define=API_BASE_URL=http://10.0.2.2:5130
```

Use `flutter devices` to find the emulator ID.

**Windows administration app**

```powershell
cd ui/motobuddy_admin
flutter pub get
flutter run -d windows --dart-define=API_BASE_URL=http://localhost:5130
```

For a browser preview, use `-d web-server --web-hostname 127.0.0.1` and set `API_BASE_URL` to `http://127.0.0.1:5130`. The default backend configuration allows web previews on port **5173** for the rider app and **5174** for administration. Pass the appropriate port with `--web-port`.

## Recommendations

MotoBuddy uses matrix factorization to recommend routes and rides from rider interactions. Administrators can request training, inspect evaluation metrics, and activate a model from the administration app. [Recommendation documentation](recommender-dokumentacija.md)

## Backend tests

With the .NET 10 SDK and Python 3 installed, run the smoke tests from the repository root.

```bash
dotnet build Motobuddy.sln
python3 tests/core_smoke.py
```

The tests start a temporary API with SQLite and a local routing fixture. They cover authentication, route and ride workflows, moderation, reporting, and model training and activation.
