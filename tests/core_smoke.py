"""Exercise the API through HTTP with a temporary database and a stub OSRM server.

Run after dotnet build: python3 tests/core_smoke.py
"""

from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import secrets
import socket
from subprocess import Popen
from tempfile import TemporaryDirectory
from threading import Thread
from time import sleep
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


ROOT = Path(__file__).resolve().parents[1]
API_DIR = ROOT / "src" / "Motobuddy.WebAPI"
API_DLL = API_DIR / "bin" / "Debug" / "net10.0" / "Motobuddy.WebAPI.dll"


class RoutingFixture(BaseHTTPRequestHandler):
    def do_GET(self):
        if not self.path.startswith("/route/v1/driving/"):
            self.send_error(404)
            return
        if self.path.startswith("/route/v1/driving/0.000000,0.000000"):
            response = {"code": "NoSegment"}
        else:
            response = {
                "code": "Ok",
                "routes": [{
                    "distance": 24500,
                    "duration": 1452,
                    "geometry": {"coordinates": [[18.411, 43.856], [18.22, 43.82], [18.164, 43.825]]},
                }],
            }
        body = json.dumps(response).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *_):
        pass


def check(base):
    for origin, allowed in (("http://localhost:5173", True), ("https://example.test", False)):
        request = Request(base + "/api/accounts/login", headers={
            "Origin": origin,
            "Access-Control-Request-Method": "POST",
            "Access-Control-Request-Headers": "content-type,authorization",
        }, method="OPTIONS")
        with urlopen(request, timeout=15) as response:
            assert (response.headers.get("Access-Control-Allow-Origin") == origin) == allowed

    def api(method, path, body=None, token=None, expect=200):
        headers = {"Content-Type": "application/json"}
        if token:
            headers["Authorization"] = f"Bearer {token}"
        request = Request(base + path, None if body is None else json.dumps(body).encode(),
                          headers, method=method)
        try:
            response = urlopen(request, timeout=15)
        except HTTPError as exc:
            response = exc
        with response:
            payload = response.read()
            codes = expect if isinstance(expect, tuple) else (expect,)
            assert response.code in codes, (method, path, response.code, payload)
            return response.code, json.loads(payload) if payload else None

    def login(email):
        return api("POST", "/api/accounts/login", {"email": email, "password": password})[1]

    def register(name):
        email = f"{name}@example.test"
        profile = api("POST", "/api/accounts/register",
                      {"email": email, "displayName": name, "password": password,
                       "role": "Administrator"}, expect=201)[1]
        assert profile["role"] == "Rider"
        return login(email)["accessToken"], profile["id"]

    password = "motobuddy-smoke-password"
    api("GET", "/swagger/v1/swagger.json")
    api("GET", "/api/routes", expect=401)
    organizer, _ = register("organizer")
    first, first_id = register("first")
    second, second_id = register("second")
    admin = login("admin@example.test")["accessToken"]
    api("PUT", "/api/accounts/me", {"displayName": "First Rider", "motorcycleType": "Touring"},
        token=first)
    api("GET", "/api/categories/admin", token=first, expect=403)
    extra = {"kind": "RidingStyle", "name": "Dual sport", "isActive": True}
    extra_id = api("POST", "/api/categories", extra, admin, 201)[1]["id"]
    api("POST", "/api/categories", {**extra, "name": "dual sport"}, admin, 409)
    categories = api("GET", "/api/categories", token=organizer)[1]
    ids = {row["kind"]: row["id"] for row in categories if row["id"] in (1, 3, 5)}
    points = [{"latitude": 43.856, "longitude": 18.411}, {"latitude": 43.825, "longitude": 18.164}]
    api("POST", "/api/routes/plan", {"waypoints": [points[0]]}, organizer, 400)
    api("POST", "/api/routes/plan", {"waypoints": [points[0], None]}, organizer, 400)
    api("POST", "/api/routes/plan",
        {"waypoints": [{"latitude": 0, "longitude": 0}, points[1]]}, organizer, 400)
    planned = api("POST", "/api/routes/plan", {"waypoints": points}, organizer)[1]
    assert planned["distanceMeters"] == 24500 and len(planned["geometry"]) == 3
    route = {
        "name": "Sarajevo to Kiseljak", "region": "Sarajevo", "visibility": "Public",
        "waypoints": points, "styleId": ids["RidingStyle"], "surfaceId": ids["Surface"],
        "difficultyId": ids["Difficulty"],
    }
    public_id = api("POST", "/api/routes", route, organizer, 201)[1]["route"]["id"]
    private_id = api("POST", "/api/routes", {**route, "visibility": "Private", "styleId": extra_id},
                     organizer, 201)[1]["route"]["id"]
    api("PUT", f"/api/categories/{extra_id}", {**extra, "isActive": False}, admin)
    api("POST", "/api/routes", {**route, "styleId": extra_id}, organizer, 400)
    assert api("GET", f"/api/routes/{private_id}", token=organizer)[1]["route"]["style"]["isActive"] is False
    api("GET", f"/api/routes/{private_id}", token=first, expect=404)
    api("PUT", f"/api/routes/{public_id}", route, first, 404)
    api("PUT", f"/api/routes/{public_id}/rating", {"stars": 5}, first, 204)
    api("PUT", f"/api/routes/{public_id}/favorite", token=first, expect=204)
    api("PUT", f"/api/routes/{public_id}/favorite", token=first, expect=204)
    assert api("GET", "/api/routes/favorites", token=first)[1]["total"] == 1
    search = api("GET", "/api/routes?region=sarajevo&minKm=20&maxKm=30&minRating=5", token=first)[1]
    assert [row["id"] for row in search["items"]] == [public_id]

    ride = {
        "routeId": private_id, "title": "Weekend ride", "pace": "Relaxed",
        "startsAt": (datetime.now(timezone.utc) + timedelta(days=2)).isoformat(),
        "meetingPlace": "Sarajevo station", "capacity": 1, "approval": "Manual",
    }
    api("POST", "/api/rides", ride, first, 404)
    api("POST", "/api/rides", {**ride, "startsAt": "2020-01-01T00:00:00Z"}, organizer, 400)
    private_ride = api("POST", "/api/rides", ride, organizer, 201)[1]["ride"]["id"]
    assert api("GET", f"/api/rides/{private_ride}", token=first)[1]["ride"]["routeId"] is None
    api("GET", f"/api/rides/{private_ride}/path", token=first, expect=404)
    registration = f"/api/rides/{private_ride}/registration"
    assert api("POST", registration, token=first)[1]["status"] == "Pending"
    api("POST", registration, token=first, expect=409)
    api("POST", registration, token=second)
    api("PUT", f"/api/rides/{private_ride}/participants/{first_id}", {"accept": True}, organizer, 204)
    api("PUT", f"/api/rides/{private_ride}/participants/{second_id}", {"accept": True}, organizer, 409)
    api("GET", f"/api/rides/{private_ride}/path", token=first)
    api("GET", f"/api/rides/{private_ride}/path", token=second, expect=404)
    api("DELETE", registration, token=first, expect=204)
    api("GET", f"/api/rides/{private_ride}/path", token=first, expect=404)
    api("PUT", f"/api/rides/{private_ride}/participants/{second_id}", {"accept": True}, organizer, 204)
    api("PUT", f"/api/rides/{private_ride}", {**ride, "meetingPlace": "Sarajevo centre"}, organizer, 204)
    api("POST", f"/api/rides/{private_ride}/cancel", token=organizer, expect=204)
    notifications = api("GET", "/api/notifications", token=second)[1]["items"]
    assert [item["type"] for item in notifications][:3] == ["rideCancelled", "rideUpdated", "rideAccepted"]
    notification_id = notifications[0]["id"]
    api("PUT", f"/api/notifications/{notification_id}/read", token=first, expect=404)
    api("PUT", f"/api/notifications/{notification_id}/read", token=second, expect=204)
    api("POST", registration, token=first, expect=409)

    open_ride = api("POST", "/api/rides", {**ride, "routeId": public_id, "approval": "Open"},
                    first, 201)[1]["ride"]["id"]
    api("PUT", f"/api/routes/{public_id}", {**route, "visibility": "Private"}, organizer, 409)
    with ThreadPoolExecutor(max_workers=2) as pool:
        def join(token):
            return api("POST", f"/api/rides/{open_ride}/registration", token=token, expect=(200, 409))[0]
        assert sorted(pool.map(join, (organizer, second))) == [200, 409]
    assert api("GET", f"/api/rides/{open_ride}", token=first)[1]["ride"]["acceptedCount"] == 1


def main():
    fixture = ThreadingHTTPServer(("127.0.0.1", 0), RoutingFixture)
    Thread(target=fixture.serve_forever, daemon=True).start()
    with TemporaryDirectory() as temp, socket.socket() as port_probe:
        port_probe.bind(("127.0.0.1", 0))
        port = port_probe.getsockname()[1]
        port_probe.close()
        base = f"http://127.0.0.1:{port}"
        env = {
            **os.environ,
            "ASPNETCORE_ENVIRONMENT": "Development",
            "ASPNETCORE_URLS": base,
            "Database__Provider": "Sqlite",
            "ConnectionStrings__Motobuddy": f"Data Source={temp}/smoke.db",
            "Jwt__Key": secrets.token_hex(32),
            "Administrator__Email": "admin@example.test",
            "Administrator__Password": "motobuddy-smoke-password",
            "Routing__BaseUrl": f"http://127.0.0.1:{fixture.server_port}/",
        }
        with (Path(temp) / "api.log").open("w+") as log, Popen(
            ["dotnet", str(API_DLL)], cwd=API_DIR, env=env, stdout=log, stderr=log
        ) as api:
            try:
                for _ in range(100):
                    if api.poll() is not None:
                        raise RuntimeError("API exited during startup")
                    try:
                        with urlopen(base + "/health", timeout=1):
                            break
                    except URLError:
                        sleep(.1)
                else:
                    raise RuntimeError("API startup timed out")
                check(base)
            except Exception:
                log.seek(0)
                print(log.read())
                raise
            finally:
                if api.poll() is None:
                    api.terminate()
                fixture.shutdown()
    print("Core HTTP smoke test passed")


if __name__ == "__main__":
    main()
