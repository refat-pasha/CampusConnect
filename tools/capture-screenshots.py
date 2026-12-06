"""Capture screenshots of the running CampusConnect site for visual verification.

Logs in as each demo role and shoots the pages that matter for a portfolio review.
Kept out of the repository: it writes to a temp folder and is git-ignored at the root.
"""

import sys
from pathlib import Path

from playwright.sync_api import sync_playwright

BASE = "http://127.0.0.1:5188"
PASSWORD = "Campus!Demo1"
OUT = Path("shots")

SHOTS = [
    ("admin@campusconnect.test", "/Dashboard", "admin-dashboard"),
    ("admin@campusconnect.test", "/Departments", "admin-departments"),
    ("admin@campusconnect.test", "/Courses", "admin-courses"),
    ("admin@campusconnect.test", "/Programs", "admin-programs"),
    ("admin@campusconnect.test", "/Semesters", "admin-semesters"),
    ("admin@campusconnect.test", "/Classrooms", "admin-classrooms"),
    ("admin@campusconnect.test", "/Students", "admin-students"),
    ("admin@campusconnect.test", "/Teachers", "admin-teachers"),
    ("admin@campusconnect.test", "/Students/Create", "form-student-create"),
    ("admin@campusconnect.test", "/Semesters/Create", "form-semester-create"),
    ("student@campusconnect.test", "/Dashboard", "student-dashboard"),
    ("student@campusconnect.test", "/Results", "student-results"),
    ("student@campusconnect.test", "/Fees/MyFees", "student-fees"),
    ("teacher@campusconnect.test", "/Attendance", "teacher-attendance"),
]


def login(page, email):
    page.goto(f"{BASE}/Account/Login", wait_until="networkidle")
    page.fill("#Email", email)
    page.fill("#Password", PASSWORD)
    page.click("button[type=submit]")
    page.wait_for_load_state("networkidle")


def main():
    OUT.mkdir(exist_ok=True)
    failures = []

    # One session per role, reused for all that role's pages.
    #
    # Signing in per screenshot tripped the credential rate limiter (10/minute per address,
    # added deliberately), so the last shots captured a 429 instead of the page. Reusing a
    # context keeps the number of sign-ins equal to the number of roles.
    by_email = {}
    for email, path, name in SHOTS:
        by_email.setdefault(email, []).append((path, name))

    with sync_playwright() as p:
        browser = p.chromium.launch()

        for email, pages in by_email.items():
            context = browser.new_context(viewport={"width": 1440, "height": 1000})
            page = context.new_page()

            try:
                login(page, email)
            except Exception as exc:  # noqa: BLE001
                for _, name in pages:
                    failures.append((name, f"login failed: {exc}"))
                    print(f"FAIL {name:24} login failed: {exc}")
                context.close()
                continue

            for path, name in pages:
                try:
                    page.goto(f"{BASE}{path}", wait_until="networkidle")

                    # Tables and charts settle after the initial paint.
                    page.wait_for_timeout(700)

                    target = OUT / f"{name}.png"
                    page.screenshot(path=str(target), full_page=True)
                    print(f"OK   {name:24} {target.stat().st_size:>8} bytes")
                except Exception as exc:  # noqa: BLE001
                    failures.append((name, str(exc)))
                    print(f"FAIL {name:24} {exc}")

            context.close()

        browser.close()

    if failures:
        print(f"\n{len(failures)} screenshot(s) failed", file=sys.stderr)
        return 1

    print("\nAll screenshots captured.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
