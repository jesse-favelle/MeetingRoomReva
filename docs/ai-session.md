# AI Session Commands

Commands given to the AI assistant during this project session, in chronological order.

## 1

```text
I'm creating this application

Column | Data type | Constraints
Id | Integer | Primary key
Name | VARCHAR(100) | Not null, unique
CreatedAt | TIMESTAMPTZ | Not null

Bookings

Column | Data type | Constraints
Id | UUID | Primary key
RoomId | Integer | Foreign key, not null
Name | VARCHAR(255) | Not null
StartTime | TIMESTAMPTZ | Not null
EndTime | TIMESTAMPTZ | Not null
CreatedAt | TIMESTAMPTZ | Not null
CancelledAt | TIMESTAMPTZ | Nullable

Sql Lite DB

Build a small app for booking meeting rooms. Two people may try to book the same room at the same time. Your system must prevent overlapping bookings, even when both requests arrive together. Use .net/sql lite

Seed three meeting rooms

GET /meetings

{
    name
    Starttime
    Endtime
    roomName
}

POST /meeting

{
    startDateTime
    EndDateTime
    Name String
    RoomId
}

DELETE /meeting

{
    Name
}

Frontend using javascript

Form For Entry

Name/StartTime/EndTime/DayPicker


Pull List of meetings

Write integration tests covering all API actions. Verify database results for overlapping and adjacent bookings, invalid times, and booking a cancelled slot. Include a test that sends two competing API requests concurrently and verifies that exactly one succeeds and only one booking is saved. Include one frontend interaction test.

Tests

List the three seeded rooms

Retrieve bookings for a selected day

Create a valid booking

Reject every type of overlap (parameterized test)

Allow adjacent bookings in both directions

Allow identical times in different rooms

Reject invalid time ranges

Reject bookings spanning multiple days

Cancel a booking and rebook its slot

Concurrent overlapping requests: exactly one succeeds

Verify persisted database state

One frontend interaction test

Share a link to a public Git repository with setup and test commands, sample data, and a short README explaining your concurrency approach, trade-offs, and what you would improve next. Keep the repository small and easy to run. A reviewer should be able to set it up in a few minutes.
```

## 2

```text
Can you ask me any questions if you're unsure
```

## 3

```text
I'll add and commit myself
```

## 4

```text
Can you better seperate these out so that we have Services/repository files and not everything is in the controller
```

## 5

```text
can you move line 27 to 56 to a different file I want my program file to not have db commands in it
```

## 6

```text
Can you remove any weatherforecast files that are in the default scaffold out
```

## 7

```text
Can you update the frontend to remove this

[Rroomly](http://localhost:5000/)
A little more room to think.
YOUR SPACE, SORTED

# Make room for
great ideas.
Find a time, pick your room, and bring your people together.

as well as the plus button next to the new reservation panel
```

## 8

```text
Concurrent adjacent bookings both succeed

Concurrent bookings in different rooms both succeed

Booking against a nonexistent room

Cancellation of a nonexistent booking

Empty or whitespace booking name

Cancelled bookings do not appear as active

Midnight boundary handling

Multiple competing concurrent requests

Concurrent cancellation and creation

Repeated cancellation

Timezone normalization

Database persistence across application restarts

Repeated database seeding
```

## 9

```text
Can you also update the get meetings endpoint so it can get both an individual day or all meetings but make sure we paginate all meetings
```

## 10

```text
can you make a mermaid chart using this information that I can paste into the .md file

As traffic expands and the app grows we could move this to a microservice approach with the following infra:
An Api Gateway/Load Balancer to distiribute requests across applications/rate limiting
We would also allow Users to login using the API Gateway and JWT token
Event Bus to create/send events.
Seperate Services for Booking, Availability, Analytics and Notifications to allow scaling independently, improved fault tolerance.

Move to PostgresSQL handle row-level locking, read replicas. point-in-time recovery, multiple concurrent writers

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
```

## 11

```text
can you link the architecure diagram to the readme
```

## 12

```text
Can you copy all the commands I gave you in the session to the ai-session.md file and link to it from the readme
```

## 13

```text
I'm getting this error when trying to book a room that starts 1:26 pm and ends at 11:29 pm A booking must start and end on the same UTC date.
```

## 14

```text
Times should be displayed as UTC
```

## 15

```text
I killed the process there
```

## 16

```text
can you move all the booking tests into one file
```

## 17

```text
The times displayed should be UTC so that if I book a room from 11:30 pm to 11:59 pm it shows up in the plan box. Can you also display the day that the room is booked to that entry
```

## 18

```text
Can you store these not using UTC but using the browser timezone and then when getting the meetings for that day use the timezone so that we don't miss a meeting that would show up the next day if using UTC
```

## 19

```text
When cancelling I'm getting this error More than one active booking has that name; cancellation is ambiguous.
```

## 20

```text
can you display the time/day in the browser timezone and not utc
```

## 21

```text
can you append this chat to the ai-session.md
```