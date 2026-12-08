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
import sqlite3
import struct
from subprocess import Popen
from tempfile import TemporaryDirectory
from threading import Thread
from time import sleep
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
import zlib
from urllib.parse import urlsplit, parse_qs


ROOT = Path(__file__).resolve().parents[1]
API_DIR = ROOT / "src" / "Motobuddy.WebAPI"
API_DLL = API_DIR / "bin" / "Debug" / "net10.0" / "Motobuddy.WebAPI.dll"


class RoutingFixture(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path.startswith("/v1/forecast"):
            day = parse_qs(urlsplit(self.path).query)["start_date"][0]
            response = {"hourly": {
                "time": [f"{day}T{hour:02d}:00" for hour in range(24)],
                "temperature_2m": [12.5] * 24,
                "precipitation": [0.5] * 24,
                "wind_speed_10m": [11.0] * 24,
            }}
        elif not self.path.startswith("/route/v1/driving/"):
            self.send_error(404)
            return
        elif self.path.startswith("/route/v1/driving/0.000000,0.000000"):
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


def check(base, database):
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
        if isinstance(body, tuple):
            headers["Content-Type"], payload = body
        else:
            payload = None if body is None else json.dumps(body).encode()
        request = Request(base + path, payload, headers, method=method)
        try:
            response = urlopen(request, timeout=15)
        except HTTPError as exc:
            response = exc
        with response:
            payload = response.read()
            codes = expect if isinstance(expect, tuple) else (expect,)
            assert response.code in codes, (method, path, response.code, payload)
            content_type = response.headers.get_content_type()
            return response.code, (payload if content_type in ("application/pdf", "image/jpeg")
                                   else payload.decode() if content_type in ("text/csv", "application/gpx+xml")
                                   else json.loads(payload) if payload else None)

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
    organizer, organizer_id = register("organizer")
    first, first_id = register("first")
    second, second_id = register("second")
    admin = login("admin@example.test")["accessToken"]

    def png_chunk(kind, content):
        return (struct.pack("!I", len(content)) + kind + content
                + struct.pack("!I", zlib.crc32(kind + content)))

    png = (b"\x89PNG\r\n\x1a\n" + png_chunk(b"IHDR", struct.pack("!IIBBBBB", 1, 1, 8, 2, 0, 0, 0))
           + png_chunk(b"IDAT", zlib.compress(b"\x00\xd4\x8b\x64")) + png_chunk(b"IEND", b""))

    def photo_form(image, mime="image/png", **fields):
        boundary = "motobuddy-smoke-image"
        parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{value}\r\n'.encode()
                 for key, value in fields.items()]
        parts += [f'--{boundary}\r\nContent-Disposition: form-data; name="photo"; filename="image.png"\r\n'
                  f'Content-Type: {mime}\r\n\r\n'.encode(), image, f"\r\n--{boundary}--\r\n".encode()]
        return f"multipart/form-data; boundary={boundary}", b"".join(parts)

    photo_edit = "/api/accounts/me/photo"
    photo_view = f"/api/accounts/{first_id}/photo"
    api("PUT", photo_edit, photo_form(png), expect=401)
    api("PUT", photo_edit, photo_form(b"not an image"), first, 400)
    api("PUT", photo_edit, photo_form(png, "image/jpeg"), first, 400)
    api("PUT", photo_edit, photo_form(png), first, 204)
    assert api("GET", "/api/accounts/me", token=first)[1]["hasPhoto"]
    assert api("GET", photo_view, token=second)[1].startswith(b"\xff\xd8")
    api("PUT", f"/api/community/riders/{first_id}/block", token=second, expect=204)
    api("GET", photo_view, token=second, expect=404)
    api("DELETE", f"/api/community/riders/{first_id}/block", token=second, expect=204)
    api("DELETE", photo_edit, token=first, expect=204)
    api("GET", photo_view, token=first, expect=404)

    image_notice = photo_form(png, title="Image validation", body="Image visible after publication.",
                              audience="Administrators", startsAt=(datetime.now(timezone.utc) + timedelta(hours=2)).isoformat())
    image_endpoint = "/api/admin/announcements/with-image"
    api("POST", image_endpoint, image_notice, first, 403)
    image_id = api("POST", image_endpoint, image_notice, admin, 201)[1]["id"]
    api("GET", f"/api/help/announcements/{image_id}/image", token=second, expect=404)
    assert api("GET", f"/api/admin/announcements/{image_id}/image", token=admin)[1].startswith(b"\xff\xd8")
    recommendation_admin = "/api/admin/recommendations"
    recommendations = "/api/recommendations"

    def train():
        version = api("POST", recommendation_admin + "/train", token=admin, expect=202)[1]
        for _ in range(120):
            dashboard = api("GET", recommendation_admin, token=admin)[1]
            current = next(row for row in dashboard["versions"] if row["id"] == version["id"])
            if current["status"] in {"Validated", "Failed"}:
                return current
            sleep(.25)
        raise AssertionError("Training did not finish")

    api("GET", recommendation_admin, token=first, expect=403)
    api("POST", recommendation_admin + "/train", token=first, expect=403)
    failed_model = train()
    assert failed_model["status"] == "Failed" and failed_model["rmse"] is None
    assert api("GET", recommendation_admin, token=admin)[1]["activeVersion"] is None
    api("PUT", f"{recommendation_admin}/{failed_model['id']}/activate", token=admin, expect=409)
    api("PUT", "/api/accounts/me", {"displayName": "First Rider", "motorcycleType": "Touring"},
        token=first)
    api("GET", "/api/categories/admin", token=first, expect=403)
    extra = {"kind": "RidingStyle", "name": "Dual sport", "isActive": True}
    extra_id = api("POST", "/api/categories", extra, admin, 201)[1]["id"]
    api("POST", "/api/categories", {**extra, "name": "dual sport"}, admin, 409)
    categories = api("GET", "/api/categories?pageSize=100", token=organizer)[1]["items"]
    region_ids = {row["name"]: row["id"] for row in categories if row["kind"] == "Region"}
    topic_ids = {row["name"]: row["id"] for row in categories if row["kind"] == "SupportTopic"}
    ids = {row["kind"]: row["id"] for row in categories if row["id"] in (1, 3, 5)}
    points = [{"latitude": 43.856, "longitude": 18.411}, {"latitude": 43.825, "longitude": 18.164}]
    api("POST", "/api/routes/plan", {"waypoints": [points[0]]}, organizer, 400)
    api("POST", "/api/routes/plan", {"waypoints": [points[0], None]}, organizer, 400)
    api("POST", "/api/routes/plan",
        {"waypoints": [{"latitude": 0, "longitude": 0}, points[1]]}, organizer, 400)
    planned = api("POST", "/api/routes/plan", {"waypoints": points}, organizer)[1]
    assert planned["distanceMeters"] == 24500 and len(planned["geometry"]) == 3
    route = {
        "name": "Sarajevo to Kiseljak", "regionId": region_ids["Sarajevo"], "visibility": "Public",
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
    def on_day(offset):
        return (datetime.fromisoformat(ride["startsAt"]) + timedelta(days=offset)).isoformat()

    api("POST", "/api/rides", ride, first, 404)
    api("POST", "/api/rides", {**ride, "startsAt": "2020-01-01T00:00:00Z"}, organizer, 400)
    private_ride = api("POST", "/api/rides", ride, organizer, 201)[1]["ride"]["id"]
    api("POST", "/api/rides", ride, organizer, 409)
    assert api("GET", f"/api/rides/{private_ride}", token=first)[1]["ride"]["routeId"] is None
    api("GET", f"/api/rides/{private_ride}/path", token=first, expect=404)
    registration = f"/api/rides/{private_ride}/registration"
    ride_chat = f"/api/community/conversations/ride/{private_ride}"
    api("GET", ride_chat, token=first, expect=404)
    api("POST", ride_chat, {"text": "Private chat"}, first, 404)
    assert api("POST", registration, token=first)[1]["status"] == "Pending"
    api("POST", registration, token=first, expect=409)
    api("GET", ride_chat, token=first, expect=404)
    api("POST", registration, token=second)
    api("PUT", f"/api/rides/{private_ride}/participants/{first_id}", {"accept": True}, organizer, 204)
    second_decision = f"/api/rides/{private_ride}/participants/{second_id}"
    api("PUT", second_decision, {"accept": True}, organizer, 409)
    api("PUT", second_decision, {"accept": False}, organizer, 400)
    reason = "The requested starting group is full."
    api("PUT", second_decision, {"accept": False, "reason": reason}, organizer, 204)
    history = api("GET", second_decision + "/history", token=organizer)[1]["items"]
    assert [event["status"] for event in history] == ["Declined", "Pending"]
    assert history[0]["actor"] == "organizer" and history[0]["reason"] == reason
    api("GET", second_decision + "/history", token=first, expect=404)
    assert reason in api("GET", "/api/notifications", token=second)[1]["items"][0]["text"]
    api("GET", f"/api/rides/{private_ride}/path", token=first)
    api("POST", ride_chat, {"text": "I have the route."}, first, 204)
    assert api("GET", ride_chat, token=organizer)[1]["items"][0]["senderId"] == first_id
    api("GET", f"/api/rides/{private_ride}/path", token=second, expect=404)
    api("DELETE", registration, token=first, expect=204)
    api("GET", ride_chat, token=first, expect=404)
    api("POST", ride_chat, {"text": "Withdrawn"}, first, 404)
    assert api("GET", ride_chat, token=organizer)[1]["total"] == 1
    api("GET", f"/api/rides/{private_ride}/path", token=first, expect=404)
    api("POST", registration, token=second)
    api("PUT", second_decision, {"accept": True}, organizer, 204)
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
    overlapping_ride = api("POST", "/api/rides", {**ride, "routeId": public_id, "approval": "Open",
        "title": "Same time, different organizer"}, admin, 201)[1]["ride"]["id"]
    api("POST", f"/api/rides/{overlapping_ride}/registration", token=first, expect=409)
    api("POST", f"/api/rides/{overlapping_ride}/cancel", token=admin, expect=204)

    community = "/api/community"
    peer = f"{community}/riders/{organizer_id}"
    reverse_peer = f"{community}/riders/{second_id}"
    discussion = f"{community}/content/route/{public_id}"
    direct = f"{community}/conversations/direct"
    api("PUT", f"{peer}/follow", token=second, expect=204)
    api("PUT", f"{reverse_peer}/follow", token=organizer, expect=204)
    feed = api("GET", f"{community}/feed", token=second)[1]
    assert [item["id"] for item in feed["newRoutes"]] == [public_id]
    assert [(item["kind"], item["id"]) for item in feed["following"]] == [("route", public_id)]
    assert any(item["id"] == open_ride for item in feed["upcomingRides"])
    assert [item["id"] for item in api("GET", f"{community}/riders?name=first", token=second)[1]["items"]] == [first_id]
    api("GET", f"{community}/content/route/{private_id}", token=organizer, expect=404)
    api("PUT", f"{discussion}/reaction", token=second, expect=204)
    api("PUT", f"{discussion}/reaction", token=second, expect=204)
    api("POST", f"{discussion}/comments", {"text": "Useful route."}, second, 204)
    data = api("GET", discussion, token=second)[1]
    assert data["hasReacted"] and data["reactions"] == 1
    comment_id = data["comments"]["items"][0]["id"]
    api("DELETE", f"{discussion}/comments/{comment_id}", token=first, expect=404)
    api("DELETE", f"{discussion}/comments/{comment_id}", token=second, expect=204)
    assert api("GET", discussion, token=organizer)[1]["comments"]["total"] == 0
    ride_discussion = f"{community}/content/ride/{open_ride}"
    api("POST", f"{ride_discussion}/comments", {"text": "See you there."}, organizer, 204)
    assert api("GET", ride_discussion, token=second)[1]["comments"]["total"] == 1

    api("POST", f"{direct}/{organizer_id}", {"text": "Hello from the ride."}, second, 204)
    inbox = api("GET", f"{community}/conversations", token=organizer)[1]
    assert inbox["items"][0]["riderId"] == second_id
    message_id = api("GET", f"{direct}/{second_id}", token=organizer)[1]["items"][0]["id"]
    report = f"{direct}/{second_id}/messages/{message_id}/report"
    api("POST", report, {"reason": "Inappropriate language"}, first, 404)
    api("POST", report, {"reason": "Inappropriate language"}, organizer, 204)
    api("POST", report, {"reason": "Duplicate"}, organizer, 409)
    api("GET", f"{direct}/{organizer_id}", token=first)
    assert api("GET", f"{direct}/{organizer_id}", token=first)[1]["total"] == 0

    api("PUT", f"{peer}/block", token=second, expect=204)
    assert api("GET", f"{community}/blocked", token=second)[1]["items"][0]["id"] == organizer_id
    assert api("GET", f"{community}/conversations", token=organizer)[1]["total"] == 0
    assert api("GET", f"{community}/feed", token=second)[1]["newRoutes"] == []
    api("GET", f"/api/routes/{public_id}", token=second, expect=404)
    api("GET", f"/api/rides/{open_ride}", token=second, expect=404)
    api("GET", f"{direct}/{second_id}", token=organizer, expect=404)
    api("POST", f"{direct}/{organizer_id}", {"text": "Blocked"}, second, 404)
    api("DELETE", f"{peer}/block", token=second, expect=204)
    assert api("GET", peer, token=second)[1]["isFollowing"] is False
    assert api("GET", reverse_peer, token=organizer)[1]["isFollowing"] is False
    assert api("GET", f"{direct}/{second_id}", token=organizer)[1]["total"] == 1

    first_route = api("POST", "/api/routes", route, first, 201)[1]["route"]["id"]
    shared_ride = api("POST", "/api/rides",
                      {**ride, "startsAt": on_day(1), "routeId": first_route, "capacity": 2, "approval": "Open"},
                      first, 201)[1]["ride"]["id"]
    shared_registration = f"/api/rides/{shared_ride}/registration"
    shared_chat = f"{community}/conversations/ride/{shared_ride}"
    api("POST", shared_registration, token=organizer)
    api("POST", shared_registration, token=second)
    api("POST", shared_chat, {"text": "Shared ride chat"}, organizer, 204)
    assert api("GET", shared_chat, token=second)[1]["total"] == 1
    api("PUT", f"{peer}/block", token=second, expect=204)
    assert api("GET", shared_chat, token=second)[1]["total"] == 0
    assert api("GET", shared_chat, token=first)[1]["total"] == 1
    api("DELETE", f"/api/rides/{shared_ride}/participants/{organizer_id}", token=first, expect=204)
    api("GET", shared_chat, token=organizer, expect=404)

    with sqlite3.connect(database) as db:
        db.execute("UPDATE Messages SET IsHidden = 1 WHERE Id = ?", (message_id,))
        db.execute("UPDATE Rides SET IsHidden = 1 WHERE Id = ?", (open_ride,))
        db.execute("UPDATE Routes SET IsHidden = 1 WHERE Id = ?", (public_id,))
    api("DELETE", f"{peer}/block", token=second, expect=204)
    assert api("GET", f"{direct}/{second_id}", token=organizer)[1]["total"] == 0
    api("GET", ride_discussion, token=second, expect=404)
    api("GET", discussion, token=second, expect=404)
    assert [item["id"] for item in api("GET", f"{community}/feed", token=second)[1]["upcomingRides"]] == [shared_ride]



    api("GET", "/api/admin/riders", token=first, expect=403)
    assert api("GET", "/api/admin/riders?search=first", token=admin)[1]["items"][0]["id"] == first_id
    me_admin = api("GET", "/api/accounts/me", token=admin)[1]["id"]
    rider_action = f"/api/admin/riders/{second_id}"
    suspend = {"action": "Suspend", "reason": "Conduct", "note": "Test administrative measure",
               "until": (datetime.now(timezone.utc) + timedelta(days=1)).isoformat()}
    api("PUT", f"/api/admin/riders/{me_admin}", suspend, admin, 409)
    api("PUT", rider_action, suspend, admin, 204)
    api("GET", "/api/accounts/me", token=second, expect=401)
    denial = api("POST", "/api/accounts/login", {"email": "second@example.test", "password": password}, expect=403)[1]
    assert "Conduct" in denial["detail"]
    assert api("GET", "/api/admin/riders?status=Suspended", token=admin)[1]["total"] == 1
    api("PUT", rider_action, {"action": "Restore", "reason": "Conduct", "note": "Review complete"}, admin, 204)
    assert api("GET", f"/api/admin/history/rider/{second_id}", token=admin)[1]["total"] == 2
    assert api("GET", "/api/help/notices", token=second)[1]["total"] == 2
    api("PUT", rider_action, suspend, admin, 204)
    with sqlite3.connect(database) as db:
        db.execute("UPDATE Riders SET SuspendedUntil = '2026-01-01 00:00:00' WHERE Id = ?", (second_id,))
    assert login("second@example.test")["profile"]["id"] == second_id

    admin_route = f"/api/admin/content/route/{first_route}"
    admin_ride = f"/api/admin/content/ride/{shared_ride}"
    api("PUT", admin_route, {"action": "Remove", "reason": "Future ride guard"}, admin, 409)
    api("PUT", admin_ride, {"action": "Hide", "reason": "Moderation review"}, admin, 204)
    api("GET", f"/api/rides/{shared_ride}", token=second, expect=404)
    api("PUT", admin_ride, {"action": "Restore", "reason": "Review complete"}, admin, 204)
    assert api("GET", "/api/admin/content/ride?status=Upcoming", token=admin)[1]["total"] == 1
    assert api("GET", "/api/admin/content/route?region=Sarajevo&categoryName=Style%3A%20Touring&status=Public",
               token=admin)[1]["total"] == 1

    report_body = {"target": "route", "targetId": first_route, "reason": "Incorrect route data", "description": "Nearby road"}
    api("POST", "/api/help/reports", report_body, organizer, 204)
    api("POST", "/api/help/reports", report_body, organizer, 409)
    api("POST", "/api/help/reports", report_body, second, 204)
    reports = api("GET", "/api/admin/reports?search=route&status=Open", token=admin)[1]["items"]
    primary, duplicate = reports[0]["id"], reports[1]["id"]
    assert api("GET", f"/api/admin/reports/{primary}", token=admin)[1]["content"]["title"] == route["name"]
    api("PUT", f"/api/admin/reports/{duplicate}", {"action": "Merge", "reason": "Same route", "mergeIntoId": primary}, admin, 204)
    api("PUT", f"/api/admin/reports/{primary}", {"action": "Close", "reason": "Reviewed"}, admin, 204)
    assert api("GET", f"/api/admin/history/report/{duplicate}", token=admin)[1]["items"][0]["action"] == "Merge"
    api("POST", "/api/help/reports", report_body, second, 204)

    ticket = api("POST", "/api/help/tickets", {"title": "Map issue", "description": "Map will not load", "categoryId": topic_ids["Technical issue"]}, first, 201)[1]
    rider_ticket = f"/api/help/tickets/{ticket['id']}"
    admin_ticket = f"/api/admin/support/{ticket['id']}"
    api("GET", rider_ticket, token=second, expect=404)
    resolve = {"status": "Resolved", "priority": "High", "assignToMe": True}
    api("PUT", admin_ticket, resolve, admin, 400)
    api("PUT", admin_ticket, {**resolve, "reply": "The map is available again.", "internalNote": "Staff only"}, admin, 204)
    assert len(api("GET", admin_ticket, token=admin)[1]["replies"]) == 2
    rider_replies = api("GET", rider_ticket, token=first)[1]["replies"]
    assert [reply["text"] for reply in rider_replies] == ["The map is available again."]
    assert api("GET", "/api/help/notices", token=first)[1]["items"][0]["ticketId"] == ticket["id"]
    explained = api("POST", "/api/help/tickets",
                    {"title": "Duplicate request", "description": "Already investigated", "categoryId": topic_ids["Account"]},
                    first, 201)[1]["id"]
    api("PUT", f"/api/admin/support/{explained}", {**resolve, "resolution": "Existing issue tracked separately"}, admin, 204)
    api("PUT", f"/api/admin/support/{explained}", {**resolve, "priority": "Normal"}, admin, 204)
    assert api("GET", f"/api/help/tickets/{explained}", token=first)[1]["replies"] == []

    now = datetime.now(timezone.utc)
    announcement = {"title": "Maintenance", "body": "Map tiles may be slow.", "audience": "Riders",
                    "startsAt": (now - timedelta(hours=1)).isoformat(),
                    "expiresAt": (now + timedelta(hours=1)).isoformat()}
    api("POST", "/api/admin/announcements/preview", announcement, admin)
    assert api("GET", "/api/help/announcements", token=first)[1]["items"] == []
    api("POST", "/api/admin/announcements", announcement, admin, 201)
    api("POST", "/api/admin/announcements", {**announcement, "title": "Scheduled",
        "startsAt": (now + timedelta(hours=1)).isoformat(), "expiresAt": None}, admin, 201)
    assert [notice["title"] for notice in api("GET", "/api/help/announcements", token=first)[1]["items"]] == ["Maintenance"]
    assert api("GET", "/api/help/announcements", token=admin)[1]["items"] == []
    assert len(api("GET", "/api/admin/announcements", token=admin)[1]["items"]) == 3
    api("PUT", "/api/admin/settings/contact", {"value": "support@example.test"}, admin, 204)
    assert api("GET", "/api/admin/settings", token=admin)[1]["items"][0]["value"] == "support@example.test"
    assert api("GET", "/api/admin/analytics", token=admin)[1]["userGrowth"]
    csv = api("GET", "/api/admin/analytics/export", token=admin)[1]
    assert "Registered users" in csv and "User growth" in csv and "Staff only" not in csv
    api("POST", shared_registration, token=organizer, expect=409)
    api("PUT", admin_ride, {"action": "Cancel", "reason": "Cancel linked ride"}, admin, 204)
    assert api("GET", f"/api/rides/{shared_ride}", token=second)[1]["ride"]["status"] == "Cancelled"
    api("PUT", admin_route, {"action": "Remove", "reason": "No future rides remain"}, admin, 204)
    api("PUT", admin_route, {"action": "Restore", "reason": "Removal is permanent"}, admin, 409)


    prefs = {"rideRegistration": True, "rideChanges": True, "messages": True,
             "savedSearches": True, "announcements": True}
    assert api("GET", "/api/rider-tools/preferences", token=second)[1]["messages"] is True
    api("PUT", "/api/rider-tools/preferences", {**prefs, "messages": False, "announcements": False}, second)
    assert api("GET", "/api/help/announcements", token=second)[1]["items"] == []
    api("POST", f"/api/community/conversations/direct/{second_id}", {"text": "Muted notification"}, organizer, 204)
    api("PUT", "/api/rider-tools/preferences", prefs, second)
    muted_notices = api("GET", "/api/rider-tools/notices", token=second)[1]["total"]
    api("POST", f"/api/community/conversations/direct/{second_id}", {"text": "Alert for new message"}, organizer, 204)
    notices = api("GET", "/api/rider-tools/notices", token=second)[1]
    assert notices["total"] == muted_notices + 1
    assert notices["items"][0]["kind"] == "message"

    gpx = ('<gpx xmlns="http://www.topografix.com/GPX/1/1" version="1.1" creator="fixture">'
           '<trk><name>GPX forest loop</name><trkseg>'
           '<trkpt lat="43.85" lon="18.4"/><trkpt lat="43.86" lon="18.41"/>'
           '<trkpt lat="43.85" lon="18.4"/></trkseg></trk></gpx>')
    preview = api("POST", "/api/routes/gpx/preview", {"gpx": gpx}, second)[1]
    assert len(preview["path"]["geometry"]) == 3
    assert preview["path"]["distanceMeters"] > 0
    api("POST", "/api/routes/gpx/preview",
        {"gpx": "<!DOCTYPE gpx [<!ELEMENT gpx ANY>]><gpx/>"}, second, 400)
    api("POST", "/api/routes/gpx/preview",
        {"gpx": gpx.replace('lat="43.86"', 'lat="120"')}, second, 400)

    search_id = api("POST", "/api/rider-tools/searches",
                    {"kind": "route", "label": "Forest routes", "name": "forest", "styleId": 1}, second, 201)[1]["id"]
    assert api("GET", "/api/rider-tools/searches", token=first)[1]["items"] == []
    imported = api("POST", "/api/routes/gpx/import", {"gpx": gpx, "route": {
        **route, "name": preview["name"], "visibility": "Private",
        "waypoints": preview["path"]["waypoints"],
    }}, organizer, 201)[1]
    imported_id = imported["route"]["id"]
    imported_path = f"/api/routes/{imported_id}"
    assert imported["path"]["geometry"] == preview["path"]["geometry"]
    api("GET", imported_path + "/gpx", token=second, expect=404)
    assert api("GET", "/api/rider-tools/notices", token=second)[1]["total"] == muted_notices + 1
    exported = api("GET", imported_path + "/gpx", token=organizer)[1]
    assert api("POST", "/api/routes/gpx/preview", {"gpx": exported}, organizer)[1]["path"]["geometry"] == preview["path"]["geometry"]
    api("PUT", imported_path, {**route, "name": preview["name"], "waypoints": preview["path"]["waypoints"]}, organizer, 204)
    notice = api("GET", "/api/rider-tools/notices", token=second)[1]["items"][0]
    assert notice["kind"] == "savedSearch" and notice["routeId"] == imported_id
    api("PUT", f"/api/rider-tools/notices/{notice['id']}/read", token=first, expect=404)
    api("PUT", f"/api/rider-tools/notices/{notice['id']}/read", token=second, expect=204)
    assert api("GET", "/api/rider-tools/notices", token=second)[1]["items"][0]["isRead"]
    clone = api("POST", imported_path + "/clone", token=second, expect=201)[1]
    assert clone["sourceRouteId"] == imported_id and clone["route"]["visibility"] == "Private"
    api("GET", f"/api/routes/{clone['route']['id']}", token=first, expect=404)
    api("DELETE", f"/api/rider-tools/searches/{search_id}", token=first, expect=204)
    assert len(api("GET", "/api/rider-tools/searches", token=second)[1]["items"]) == 1

    api("POST", "/api/rider-tools/searches", {"kind": "ride", "label": "Relaxed rides",
        "name": "forest", "pace": "Relaxed", "hasSpace": True}, second, 201)
    new_ride = api("POST", "/api/rides", {**ride, "startsAt": on_day(2), "routeId": imported_id, "title": "Forest ride", "capacity": 2,
        "approval": "Open"}, organizer, 201)[1]["ride"]["id"]
    ride_url = f"/api/rides/{new_ride}"
    assert api("GET", "/api/rides?name=Forest&pace=Relaxed&hasSpace=true", token=second)[1]["total"] == 1
    assert api("GET", "/api/rider-tools/notices", token=second)[1]["items"][0]["rideId"] == new_ride
    assert api("GET", ride_url + "/weather", token=second)[1]["forecast"]["temperatureC"] == 12.5

    alert_path = f"/api/rider-tools/routes/{imported_id}/alerts"
    api("POST", alert_path, {"kind": "Closure", "text": "Road closed at the junction.",
        "expiresAt": (now + timedelta(days=1)).isoformat()}, second, 204)
    alert_id = api("GET", alert_path, token=first)[1]["items"][0]["id"]
    api("POST", "/api/help/reports", {"target": "roadAlert", "targetId": alert_id, "reason": "Already reopened"}, first, 204)
    with sqlite3.connect(database) as db:
        db.execute("UPDATE RoadAlerts SET ExpiresAt = '2000-01-01 00:00:00' WHERE Id = ?", (alert_id,))
    assert api("GET", alert_path, token=first)[1]["items"] == []

    api("POST", ride_url + "/registration", token=second)
    api("POST", ride_url + "/registration", token=first)
    api("POST", ride_url + "/complete", {"attendedRiderIds": [second_id]}, organizer, 409)
    with sqlite3.connect(database) as db:
        db.execute("UPDATE Rides SET StartsAt = '2000-01-01 00:00:00' WHERE Id = ?", (new_ride,))
    api("POST", ride_url + "/complete", {"attendedRiderIds": [organizer_id]}, organizer, 400)
    api("POST", ride_url + "/complete", {"attendedRiderIds": [second_id]}, first, 404)
    api("POST", ride_url + "/complete", {"attendedRiderIds": [second_id]}, organizer, 204)
    assert api("GET", ride_url, token=second)[1]["attended"]
    assert api("GET", ride_url + "/weather", token=second)[1]["forecast"] is None
    review = {"stars": 5, "review": "Great ride."}
    api("POST", ride_url + "/verified-reviews", review, first, 403)
    api("POST", ride_url + "/verified-reviews", review, second, 204)
    api("POST", ride_url + "/verified-reviews", review, second, 409)
    assert api("GET", imported_path + "/verified-reviews", token=first)[1]["items"][0]["stars"] == 5


    def training_route(name, region="Sarajevo", visibility="Public"):
        return api("POST", "/api/routes", {**route, "name": name, "regionId": region_ids[region],
                   "visibility": visibility}, organizer, 201)[1]["route"]["id"]

    a = training_route("Matrix route A")
    b = training_route("Matrix route B")
    c = training_route("Matrix route C")
    private_model_route = training_route("Private matrix route", visibility="Private")
    for rider_token, interactions in ((first, [(a, 5), (b, 4)]),
                                      (second, [(a, 4), (b, 5), (c, 5)]),
                                      (admin, [(a, 3), (b, 4), (c, 3)])):
        for route_id, stars in interactions:
            api("PUT", f"/api/routes/{route_id}/rating", {"stars": stars}, rider_token, 204)
    api("PUT", f"/api/routes/{b}/favorite", token=first, expect=204)
    api("PUT", f"/api/community/content/route/{c}/reaction", token=second, expect=204)
    eligible_ride = api("POST", "/api/rides", {**ride, "routeId": c, "title": "Eligible matrix ride", "startsAt": on_day(3),
        "capacity": 4, "approval": "Open"}, organizer, 201)[1]["ride"]["id"]
    full_ride = api("POST", "/api/rides", {**ride, "routeId": c, "title": "Full matrix ride", "startsAt": on_day(4),
        "capacity": 1, "approval": "Open"}, organizer, 201)[1]["ride"]["id"]
    api("POST", f"/api/rides/{full_ride}/registration", token=second)
    cancelled_ride = api("POST", "/api/rides", {**ride, "routeId": c, "title": "Cancelled matrix ride", "startsAt": on_day(5)},
                         organizer, 201)[1]["ride"]["id"]
    api("POST", f"/api/rides/{cancelled_ride}/cancel", token=organizer, expect=204)
    private_model_ride = api("POST", "/api/rides", {**ride, "routeId": private_model_route, "title": "Private matrix ride", "startsAt": on_day(6)},
                             organizer, 201)[1]["ride"]["id"]
    fallback = api("GET", recommendations, token=first)[1]
    assert fallback["modelVersion"] is None
    assert any(x["id"] == c and x["basis"] == "popular" and x["predictedInterest"] is None for x in fallback["routes"])
    assert private_model_route not in {x["id"] for x in fallback["routes"]}
    assert not {private_model_ride, full_ride, cancelled_ride} & {x["id"] for x in fallback["rides"]}

    model = train()
    assert model["status"] == "Validated", model
    assert model["evaluationPairs"] > 0 and model["trainingPairs"] > model["evaluationPairs"]
    assert model["rmse"] is not None and model["mae"] is not None and model["baselineRmse"] is not None
    assert api("GET", recommendation_admin, token=admin)[1]["activeVersion"] is None
    activate = f"{recommendation_admin}/{model['id']}/activate"
    api("PUT", activate, token=first, expect=403)
    api("PUT", activate, token=admin, expect=204)
    personalized = api("GET", recommendations, token=first)[1]
    assert personalized["modelVersion"] == model["id"]
    assert any(x["id"] == c and x["basis"] == "model" and 1 <= x["predictedInterest"] <= 5
               for x in personalized["routes"]), personalized
    assert any(x["id"] == eligible_ride and x["basis"] == "model" for x in personalized["rides"])
    assert set(x["id"] for x in personalized["routes"]).isdisjoint({a, b, private_model_route})
    api("PUT", f"/api/admin/content/route/{c}", {"action": "Hide", "reason": "Test model visibility"}, admin, 204)
    hidden = api("GET", recommendations, token=first)[1]
    assert all(x["routeId"] != c for x in hidden["routes"] + hidden["rides"])
    api("PUT", f"/api/admin/content/route/{c}", {"action": "Restore", "reason": "Visibility tested"}, admin, 204)
    api("PUT", f"/api/community/riders/{organizer_id}/block", token=first, expect=204)
    assert api("GET", recommendations, token=first)[1]["routes"] == []
    api("DELETE", f"/api/community/riders/{organizer_id}/block", token=first, expect=204)

    api("PUT", f"{recommendations}/ride/{eligible_ride}/dismiss", token=first, expect=204)
    after_dismiss = api("GET", recommendations, token=first)[1]
    assert any(x["id"] == c for x in after_dismiss["routes"])
    assert all(x["id"] != eligible_ride for x in after_dismiss["rides"])
    api("PUT", f"{recommendations}/route/{c}/dismiss", token=first, expect=204)
    api("PUT", f"{recommendations}/route/{c}/dismiss", token=first, expect=204)
    assert all(x["id"] != c for x in api("GET", recommendations, token=first)[1]["routes"])
    assert api("GET", f"/api/routes/{c}", token=first)[1]["route"]["id"] == c

    replacement = train()
    assert replacement["status"] == "Validated" and replacement["interactionCount"] > model["interactionCount"]
    assert api("GET", recommendation_admin, token=admin)[1]["activeVersion"] == model["id"]
    api("PUT", f"{recommendation_admin}/{replacement['id']}/activate", token=admin, expect=204)
    assert api("GET", recommendation_admin, token=admin)[1]["activeVersion"] == replacement["id"]
    api("PUT", activate, token=admin, expect=204)
    assert api("GET", recommendation_admin, token=admin)[1]["activeVersion"] == model["id"]

    report_path = "/api/admin/analytics/pdf/"
    api("GET", report_path + "membership", token=first, expect=403)
    reports = [api("GET", report_path + name, token=admin)[1]
               for name in ("routes-and-rides", "membership")]
    assert all(report.startswith(b"%PDF-") for report in reports)
    assert reports[0] != reports[1]

    competing_session = login("first@example.test")["accessToken"]
    api("POST", "/api/accounts/logout", token=first, expect=204)
    api("GET", "/api/accounts/me", token=first, expect=401)
    api("GET", "/api/accounts/me", token=competing_session)
    change = {"currentPassword": password, "newPassword": "new-smoke-password",
              "confirmPassword": "new-smoke-password"}
    api("PUT", "/api/accounts/me/password", {**change, "currentPassword": "incorrect"},
        competing_session, 400)
    api("PUT", "/api/accounts/me/password", change, competing_session, 204)
    api("GET", "/api/accounts/me", token=competing_session, expect=401)
    api("POST", "/api/accounts/login", {"email": "first@example.test", "password": password}, expect=401)
    api("POST", "/api/accounts/login", {"email": "first@example.test", "password": change["newPassword"]})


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
            "Weather__BaseUrl": f"http://127.0.0.1:{fixture.server_port}/",
            "Cors__AllowedOrigins": "http://localhost:5173",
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
                check(base, Path(temp) / "smoke.db")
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
