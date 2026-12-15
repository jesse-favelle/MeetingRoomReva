# Roomly — Meeting Room Booking

A small .NET 11 and SQLite meeting-room booking app with a plain JavaScript frontend. The database is created on first run and seeded with three rooms: Cedar, Willow, and Maple.



## Run locally

```bash
dotnet run --project src/MeetingRoomBooking.Api
```

Open [http://localhost:5027](http://localhost:5027). The SQLite file (`meeting-rooms.db`) is created in the application working directory.

## Structure

- `Controllers/` handles HTTP routes, request binding, and status-code mapping.
- `Services/` owns booking validation and workflows, including overlap and cancellation outcomes.
- `Repositories/` encapsulates EF Core queries and writes; the booking repository translates the SQLite overlap trigger into a service-level conflict.
- `Data/`, `Models/`, and `Dtos/` define persistence and API contracts.

## Test

```bash
dotnet test MeetingRoomBooking.slnx
```

The API integration tests use an isolated SQLite file per test. The browser interaction test uses Playwright; install Node.js and its Chromium browser once after building:

```bash
dotnet build tests/MeetingRoomBooking.FrontendTests
node tests/MeetingRoomBooking.FrontendTests/bin/Debug/net11.0/.playwright/package/cli.js install chromium
dotnet test tests/MeetingRoomBooking.FrontendTests
```

## API

| Method | Path | Purpose |
| --- | --- | --- |
| `GET` | `/rooms` | List the seeded meeting rooms |
| `GET` | `/meetings` | List active bookings across all days, paginated |
| `GET` | `/meetings?date=2026-01-15&timeZone=America/Los_Angeles` | List active bookings for a calendar day in the specified time zone, paginated |
| `POST` | `/meeting` | Create a booking |
| `DELETE` | `/meeting` | Cancel a booking by its unique ID |

Meeting results include `items`, `page`, `pageSize`, `totalItems`, and `totalPages`. Pages start at 1; `pageSize` defaults to 20 and is capped at 100. Add `date` to filter before paginating. The frontend supplies its browser time zone, so a selected local calendar day includes bookings whose stored UTC start falls on the adjacent UTC day. If `timeZone` is omitted, filtering uses UTC. Results sort by start time, then booking ID.

```text
GET /meetings?page=1&pageSize=20
GET /meetings?date=2026-01-15&timeZone=America/Los_Angeles&page=2&pageSize=10
```

Example request:

```json
{
  "name": "Product planning",
  "startDateTime": "2026-01-15T10:00:00Z",
  "endDateTime": "2026-01-15T11:00:00Z",
  "roomId": 1,
  "timeZone": "America/Los_Angeles"
}
```

`POST /meeting` returns `201` on success, `400` for invalid input, and `409` when the selected room is already booked. Timestamps are accepted as ISO-8601 values and stored in UTC. The optional `timeZone` field lets the API validate that the booking starts and ends on the same browser-local date. Cancellation marks a booking as cancelled rather than deleting it; cancelled records remain available in the database, but are excluded from meeting lists and no longer reserve their time.

Cancel a booking by its unique ID with `{"id":"<booking-id>"}`. Names can repeat, so the UI targets the selected booking ID rather than relying on its name.

## Concurrency approach and trade-offs

SQLite serializes database writers. In addition to a friendly availability check in the API, startup installs SQLite `BEFORE INSERT` and `BEFORE UPDATE` triggers that reject any overlapping active booking for the same room. The trigger evaluates as part of the write statement: if two requests pass the earlier availability check together, only one insert can commit and the other receives `409`. Adjacent bookings are allowed (`existing.start < new.end && existing.end > new.start` defines overlap), and cancelled rows are ignored. This database-level guard also protects writes from other application instances sharing the same SQLite file.

SQLite keeps this sample easy to run without a database server, but its single-writer model limits write throughput, and sharing a SQLite file across hosts is not a production deployment strategy. The app uses `EnsureCreated` and startup triggers rather than a migration system to keep setup short.

# Ai Usage
I used the free version of Copilot
See the [AI session command history](./docs/ai-session.md).

# Expanding this Approach

See the [future-state architecture diagram](./docs/architecture-diagram.md).

## Scaling and Infrastructure
As traffic expands and the app grows we could move this to a microservice approach with the following infra:
An Api Gateway/Load Balancer to distiribute requests across applications/rate limiting
We would also allow Users to login using the API Gateway and JWT token
Event Bus to create/send events.
Seperate Services for Booking, Availability, Analytics and Notifications to allow scaling independently, improved fault tolerance.

Move to PostgresSQL handle row-level locking, read replicas. point-in-time recovery, multiple concurrent writers
For scaling we could add read replicas and shard the database around location or property.

Add Analytics Consumer with a seperate DB to track bookings, etc
Add A Notification Consumer for sending emails/sms messages to users when a booking with a seperate DB to track notifications sent to consumers.
Add a caching layer using Redis for Room Availabilitys

Events:
UserRegistered sent from auth service to user service to create userData, analytics to contain userCreated record
UserLoggedIn sent from auth service to analytics to capture login
UserUpdated sent from Users Service to notifications/analtyics to capture updated user data
BookingCreated sent from Booking Service to Notifications to notify user, analytics to capture booking created
BookingUpdated sent from Booking Service to Notifications to notify user, analytics to capture booking updated
BookingCancelled sent from Booking Service to Notifications to notify user, analytics to capture booking cancellation
RoomCreated sent from Room Service to analytics
RoomUpdated sent from Room Service to analytics
RoomDeleted sent from Room Service to analytics



## Logging/Monitors

Reservation success rate
Booking conflict rate
Database lock wait duration
Availability search latency
Reservation creation latency
Payment failure rate
Expired reservation holds
Inventory reconciliation discrepancies
Event processing lag