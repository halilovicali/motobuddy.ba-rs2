# motobuddy.ba

motobuddy.ba is an RS2 project for planning motorcycle routes, organizing group rides, and discovering routes and riders. The submission calls for a Flutter rider app, a Flutter desktop administration app, and a shared ASP.NET Core REST API backed by a relational database.

The first phase implements the shared API. The solution follows the reference project's separation between request and response models, services and persistence, and API controllers. It uses .NET 10, EF Core, SQL Server, JWT bearer authentication, and Swagger. Development can also run locally with SQLite.

## Implementation checklist

Each checkbox names the corresponding item from the [RS2 submission](motobuddy.ba-RS2-IB220319-Ali_Halilović.pdf). Page numbers refer to the submission. A feature can appear in more than one phase when the API and app screens are separate tasks.

### 1. Shared API and ride workflow

- [x] **Opis web servisa (p. 16)** — Set up the ASP.NET Core REST API, EF Core, SQL Server migrations, local SQLite, and Swagger.
- [x] **Mobilna 1 — Korisnički profil (p. 9)** and **Opis web servisa (p. 16)** — Implement rider registration, JWT sign-in, profile editing, and administrator authorization in the API.
- [x] **Desktop 4 — Kategorije (pp. 5–6)** — Add API management for riding styles, surfaces, and difficulty levels. Keep deactivated categories on existing routes and reject duplicate active names.
- [x] **Mobilna 3 — Interaktivno planiranje ruta (p. 10)** — Calculate road geometry, distance, and estimated duration from waypoints using OSRM.
- [x] **Mobilna 3 — Interaktivno planiranje ruta (p. 10)** — Create and edit public and private routes with visibility and ownership checks.
- [x] **Mobilna 4 — Pretraga i ocjenjivanje ruta (pp. 10–11)** — Search public routes by name, region, category, distance, surface, difficulty, and rating.
- [x] **Mobilna 4 — Pretraga i ocjenjivanje ruta (pp. 10–11)** — Add API endpoints for route details, favorites, and rider ratings and reviews.
- [x] **Mobilna 5 — Kreiranje grupne vožnje (p. 11)** — Create, edit, and cancel group rides with a route, start time, meeting place, pace, and capacity.
- [x] **Mobilna 6 — Pridruživanje grupnoj vožnji (pp. 11–12)** — Support open registration, manual approval or rejection, withdrawals, and participant removal. Prevent duplicate registrations and overbooking.
- [x] **Mobilna 5 — Kreiranje grupne vožnje (p. 11)** and **Mobilna 11 — Sačuvane pretrage i korisnička obavještenja (p. 14)** — Add in-app ride notifications and mark-as-read.
- [x] **Opis web servisa (p. 16)** — Verify startup and migrations against a live SQL Server instance through Docker Compose.

### 2. Flutter rider app and community

- [x] **Mobilna 1 — Korisnički profil (p. 9)** — Build mobile registration, sign-in, profile editing, and tabs for routes, favorites, and ride history.
- [x] **Mobilna 3 — Interaktivno planiranje ruta (p. 10)** — Build an interactive OpenStreetMap route planner for start, destination, and optional waypoints.
- [x] **Mobilna 4 — Pretraga i ocjenjivanje ruta (pp. 10–11)** — Build route search, map details, favorites, and rating and review screens.
- [x] **Mobilna 5 — Kreiranje grupne vožnje (p. 11)** and **Mobilna 6 — Pridruživanje grupnoj vožnji (pp. 11–12)** — Build ride discovery, scheduling, registration, and organizer controls.
- [x] **Mobilna 2 — Početni ekran i aktivnosti zajednice (pp. 9–10)** — Add a home feed for new routes, upcoming rides, and activity from followed riders.
- [x] **Mobilna 2 — Početni ekran i aktivnosti zajednice (pp. 9–10)** and **Mobilna 7 — Komunikacija (p. 12)** — Let riders follow and block accounts and comment or react on public content.
- [x] **Mobilna 7 — Komunikacija (p. 12)** — Add direct messages and group chats for ride organizers and accepted participants. Apply blocking, membership, and moderation rules to access, and let riders report inappropriate messages.

### 3. Flutter administration, moderation, and support

- [x] **Desktop 1 — Administratorski panel (p. 4)** — Build the desktop dashboard with real metrics, date filters, and links to the underlying records.
- [x] **Desktop 2 — Upravljanje korisnicima (pp. 4–5)** — Add user search, account history, suspension and deactivation with reasons, user notifications, and safeguards for administrators.
- [x] **Desktop 3 — Upravljanje rutama i vožnjama (p. 5)** — Add route and ride moderation with filters, hide and restore actions, and removal safeguards for routes linked to future rides.
- [x] **Desktop 4 — Kategorije (pp. 5–6)** — Build the desktop screens for creating, editing, and deactivating categories.
- [x] **Mobilna 8 — Prijave i korisnička podrška (pp. 12–13)** — Let riders report profiles, comments, routes, rides, and messages. Prevent duplicate open reports from the same rider.
- [x] **Desktop 8 — Prijave neprikladnog sadržaja i postavke (pp. 7–8)** — Add an admin report queue with duplicate merging, decisions, and an audit trail. Add platform settings.
- [x] **Desktop 6 — Korisnička podrška (pp. 6–7)** and **Mobilna 8 — Prijave i korisnička podrška (pp. 12–13)** — Add rider support tickets and admin assignment, priority, replies, internal notes, resolution, and status notifications.
- [x] **Desktop 7 — Obavještenja (p. 7)** — Add administrator announcements with audience selection, preview, scheduling, expiration, and history.
- [x] **Desktop 5 — Izvještaji i analitika (biznis report) (p. 6)** — Add date-filtered aggregate reports and export for routes, rides, participation, ratings, categories, regions, and user growth.

### 4. Route tools and ride follow-up

- [x] **Mobilna 11 — Sačuvane pretrage i korisnička obavještenja (p. 14)** — Save route and ride searches and notify riders when newly published items match.
- [x] **Mobilna 11 — Sačuvane pretrage i korisnička obavještenja (p. 14)** — Add notification preferences for ride registration, event changes, messages, saved searches, and system announcements.
- [x] **Mobilna 12 — GPX uvoz, izvoz i kloniranje ruta (pp. 14–15)** — Add GPX import with preview and visibility confirmation, GPX export, and private clones linked to their source routes.
- [x] **Mobilna 13 — Vremenska prognoza i upozorenja o stanju rute (p. 15)** — Show available weather forecasts for upcoming rides.
- [x] **Mobilna 13 — Vremenska prognoza i upozorenja o stanju rute (p. 15)** — Let riders submit and report temporary road-condition alerts with expiration dates.
- [x] **Mobilna 14 — Evidencija učešća i recenzija nakon vožnje (pp. 15–16)** — Let organizers confirm attendance and allow one verified route review per rider per ride.

### 5. Recommendations and model administration

- [x] **Sistem preporuke (p. 17)** and **Mobilna 14 — Evidencija učešća i recenzija nakon vožnje (pp. 15–16)** — Train an ML.NET matrix factorization model using route ratings, rider interactions, recommendation feedback, and confirmed attendance.
- [x] **Mobilna 9 — Preporučene rute i vožnje (p. 13)** and **Mobilna 2 — Početni ekran i aktivnosti zajednice (pp. 9–10)** — Show personalized route and ride recommendations on the recommendation screen and home feed. Filter by visibility, dismissal, availability, timing, capacity, and ride status.
- [x] **Mobilna 10 — Povratna informacija i objašnjenje preporuke (pp. 13–14)** — Show explanations grounded in model data and collect “Not interested” feedback.
- [x] **Desktop 9 — Upravljanje i nadzor ML modela preporuke (p. 8)** — Add an admin model dashboard with the active version, last training date, interaction count, and measured evaluation metrics.
- [x] **Desktop 9 — Upravljanje i nadzor ML modela preporuke (p. 8)** — Let authorized administrators retrain, inspect evaluation results, and activate validated versions after successful training and metric calculation.

Ride capacity counts accepted participants in addition to the organizer. A ride using its organizer's private route can appear in the upcoming list, while its geometry is accessible through the ride only to the organizer and accepted participants. Public ratings save one editable review per rider and route. Verified post-ride reviews are tracked separately in phase 4.

## Start the core

### SQL Server with Docker Compose

1. Copy `.env.example` to `.env` and set `MOTOBUDDY_SQL_PASSWORD` and `MOTOBUDDY_JWT_KEY`. Use a strong SQL Server password and generate the signing key with `openssl rand -hex 32`.
2. For road routing, set `MOTOBUDDY_ROUTING_URL` to an OSRM server reachable from the API container, including any provider prefix. The API calls the OSRM `driving` profile with longitude/latitude coordinates and requests full GeoJSON geometry. [OSRM API documentation](https://project-osrm.org/docs/v5.24.0/api/)
3. To bootstrap the first administrator, set `MOTOBUDDY_ADMIN_EMAIL` and `MOTOBUDDY_ADMIN_PASSWORD` before startup. Public registration creates rider accounts.
4. Run `docker compose up --build`. The API applies the SQL Server migrations to `IB220319` and serves Swagger at [localhost:5130/swagger](http://localhost:5130/swagger).

### Local development with SQLite

```bash
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://localhost:5130
export Jwt__Key="$(openssl rand -hex 32)"
# Set Routing__BaseUrl to your OSRM endpoint to enable route planning.
dotnet run --project src/Motobuddy.WebAPI
```

The local database is created beside the API project. Existing SQLite databases gain the community, administration, rider tool, and recommendation tables on startup and retain their accounts, routes, and rides.

In Swagger, register a rider and call the login endpoint. Paste the returned `accessToken` into **Authorize**. Use the seeded categories to plan and save a route, then create a ride. A second rider can request a spot or join directly, depending on the ride's approval mode.

## Run the Flutter rider app

Start the backend with Docker Compose. For browser testing, rebuild the API so it accepts the local Flutter preview origin on port 5173. Set `MOTOBUDDY_ROUTING_URL` in `.env` before restarting the API if you want to plan routes.

From `ui/motobuddy_rider` with Flutter 3.50 or newer:

```bash
flutter pub get
flutter run -d web-server --web-hostname 127.0.0.1 --web-port 5173
```

Open [localhost:5173](http://localhost:5173) and create a rider account. The app uses the API at `http://localhost:5130` for the browser and `http://10.0.2.2:5130` for the Android emulator by default. For another backend address, pass `--dart-define=API_BASE_URL=...`. For Android, start an emulator, run `flutter devices`, then use `flutter run -d <device-id>`.

Use **Routes** to find routes or tap the map to plan one. Use **Rides** to schedule a ride or request a spot. Sign in with a second account to test the organizer and participant actions separately. The **Profile** screen lists your routes, favorites, and rides. Open the bell icon to view ride notifications.

Use **Home** to see recent public routes, upcoming rides, and posts from people you follow. Open **Find riders** to follow someone or start a direct conversation. **Messages** shows your direct conversations. Open **Discussion** from a public route or ride to comment or react. An organizer or accepted participant can open **Ride chat** from the ride details.

Blocking removes follows in both directions and hides direct messages and the other rider's content. Unblocking restores access to their available content and message history. Follows can be added again manually. Only organizers and currently accepted participants can view ride chat. Messages stay in the ride's history after a rider leaves, subject to blocking and moderation. The flag on a received message submits a report for moderation.

### Route tools and ride follow-up

Use **Filters → Save search** from **Routes** or **Rides**. **Profile → Saved searches** reopens the filter combination. The notification bell shows new matches, and **Profile → Notification preferences** controls ride registration, event changes, messages, saved searches, and system announcements.

Use **Import GPX** from **Routes** to review a route or a continuous track before selecting its visibility and saving it. GPX import accepts a single route or continuous track, up to 2 MB and 20,000 points. A file without usable timestamps receives a duration estimate based on 45 km/h. Route details offer GPX export and, for public routes, a private clone linked to the original. [GPX format](https://topografix.com/GPX/1/1/)

**Road alerts** on a public route lets riders post temporary conditions and report alerts for moderation. Upcoming ride details show an hourly forecast at the route start when the route is visible to the viewer and the ride is within seven days. The API uses Open-Meteo by default and accepts an alternate endpoint through `Weather__BaseUrl`. [Open-Meteo forecast documentation](https://open-meteo.com/en/docs)

After a ride starts, the organizer can complete it and select the accepted riders who attended. Confirmed attendees can leave one verified route review per ride. The ride and route details show these reviews.

### Rider reports and support

Open **Profile → Support** to create a ticket and view replies. Under the bell icon, **Platform notices** shows account notices, support updates, and active announcements. Use **Report** on a rider profile, public route, ride, comment, or received message to send it to the moderation queue.

## Run the Flutter admin app

Set `MOTOBUDDY_ADMIN_EMAIL` and `MOTOBUDDY_ADMIN_PASSWORD` before the first API startup to create the administrator. If one already exists, use its account. The API keeps existing administrators when it restarts.

From `ui/motobuddy_admin` with Flutter 3.50 or newer:

```bash
flutter pub get
flutter run -d windows
```

Use `-d linux` on a Linux machine with the Flutter desktop build tools installed. For a browser preview, run `flutter run -d web-server --web-hostname 127.0.0.1 --web-port 5174` and open [localhost:5174](http://localhost:5174). The admin app uses `http://localhost:5130` by default. For another API address, pass `--dart-define=API_BASE_URL=...`.

Use **Dashboard** to filter metrics by date, open the relevant records, or save a CSV. **Users**, **Routes**, and **Rides** show administrative actions and history. **Reports** shows the reported content alongside merge and decision controls. **Support** separates rider-visible replies from staff notes. **Announcements** previews the message before publication and keeps expired entries in administrative history.

## Recommendations and model administration

Riders can open **Recommendations** on **Home**. **Why recommended?** explains whether the item came from a model estimate or general popularity. **Not interested** removes the item from future recommendations for that rider and records feedback. A ride dismissal applies to that ride, while a route dismissal also removes rides using that route from recommendations.

In the admin app, open **Recommendations** and choose **Train a new model**. Training runs in the background. The version history shows the interaction count, training and holdout pair counts, completion time, and measured RMSE and MAE. Baseline RMSE is the error of predicting the training-set mean. All errors use a 1–5 interest scale. Use **Activate this version** to deploy any validated version or roll back to an earlier one. Training never changes which version riders use.

Training combines public route ratings, favorites, route and ride reactions, dismissal feedback, verified reviews, and confirmed attendance. The API averages weighted signals per rider–route pair and holds out up to roughly 20% of pairs for evaluation while retaining every evaluated rider and route in training. It then fits the deployable model on all eligible pairs. If there is too little overlap for a holdout, the version records the reason and remains unavailable for activation. New riders and routes without model evidence use visible public ratings, favorites, and recency as a fallback. [ML.NET matrix factorization](https://learn.microsoft.com/en-us/dotnet/machine-learning/tutorials/movie-recommendation)

## Verify the backend

```bash
dotnet build
python3 tests/core_smoke.py
```

The smoke test starts a temporary API and uses a local OSRM fixture. It checks authentication, role enforcement, route planning and search, private route access, ride approval and cancellation, notifications, concurrent requests for the final seat, follows, comments, reactions, message reporting, and access changes caused by blocking, withdrawal, removal, or moderation. It also exercises administrator authorization, account safeguards, ride cancellation before route removal, report merging, support-note privacy, announcements, settings, CSV export, notification preferences, saved search matches, GPX round trips, forecast mapping, road alert expiration, attendance, verified reviews, and the full recommendation lifecycle from sparse-data failure through actual ML.NET training, activation, feedback, visibility checks, and rollback.
