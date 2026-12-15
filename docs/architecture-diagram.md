# Architecture Diagram

This diagram describes a possible future microservice architecture as traffic and product needs grow. The services, gateway, event bus, PostgreSQL, and Redis shown here are proposed components, not all part of the current application.

## Application Architecture

```mermaid
flowchart TD
    subgraph ClientLayer["Clients"]
        Client["Users and client apps"]
    end
    subgraph EdgeLayer["Edge and Identity"]
        Gateway["API Gateway and Load Balancer"]
        Auth["Authentication Service"]
    end
    subgraph DomainLayer["Domain Services"]
        UserService["User Service"]
        BookingService["Booking Service"]
        AvailabilityService["Availability Service"]
        RoomService["Room Service"]
    end
    subgraph EventLayer["Event Processing"]
        EventBus["Event Bus"]
        Analytics["Analytics Consumer"]
        Notifications["Notification Consumer"]
        EmailSms["Email and SMS Delivery"]
    end
    subgraph DataLayer["Data Stores"]
        Postgres[("PostgreSQL Cluster")]
        Redis[("Redis Availability Cache")]
        AnalyticsDb[("Analytics Database")]
        NotificationDb[("Notification Database")]
    end

    Client -->|"Login"| Gateway
    Gateway -->|"Login credentials"| Auth
    Auth -->|"JWT"| Client
    Client -->|"JWT API requests"| Gateway
    Gateway -->|"Rate limit and load balance"| UserService
    Gateway -->|"Rate limit and load balance"| BookingService
    Gateway -->|"Rate limit and load balance"| AvailabilityService
    Gateway -->|"Rate limit and load balance"| RoomService

    UserService -->|"User data"| Postgres
    BookingService -->|"Booking data with row locking"| Postgres
    AvailabilityService -->|"Availability records"| Postgres
    RoomService -->|"Room data"| Postgres
    AvailabilityService -->|"Availability cache"| Redis

    Auth -->|"Auth events"| EventBus
    UserService -->|"User events"| EventBus
    BookingService -->|"Booking events"| EventBus
    RoomService -->|"Room events"| EventBus
    EventBus -->|"Registration creates user data"| UserService
    EventBus -->|"Domain events"| Analytics
    EventBus -->|"User and booking events"| Notifications
    Analytics -->|"Analytics records"| AnalyticsDb
    Notifications -->|"Delivery history"| NotificationDb
    Notifications -->|"Send messages"| EmailSms
```






## Component Relationships

```mermaid
flowchart LR
    subgraph cProducers["Event Producers"]
        cAuth["Authentication Service"]
        cUser["User Service"]
        cBooking["Booking Service"]
        cRoom["Room Service"]
    end
    subgraph cTransport["Messaging"]
        cBus["Event Bus"]
    end
    subgraph cConsumers["Event Consumers"]
        cAnalytics["Analytics Consumer"]
        cNotifications["Notification Consumer"]
    end
    subgraph cStores["Consumer Data Stores"]
        cAnalyticsDb[("Analytics Database")]
        cNotificationDb[("Notification Database")]
    end

    cAuth -->|"UserRegistered"| cBus
    cAuth -->|"UserLoggedIn"| cBus
    cBus -->|"UserRegistered creates user data"| cUser
    cBus -->|"UserRegistered"| cAnalytics
    cBus -->|"UserLoggedIn"| cAnalytics

    cUser -->|"UserUpdated"| cBus
    cBus -->|"UserUpdated"| cNotifications
    cBus -->|"UserUpdated"| cAnalytics

    cBooking -->|"BookingCreated"| cBus
    cBooking -->|"BookingUpdated"| cBus
    cBooking -->|"BookingCancelled"| cBus
    cBus -->|"BookingCreated"| cNotifications
    cBus -->|"BookingUpdated"| cNotifications
    cBus -->|"BookingCancelled"| cNotifications
    cBus -->|"BookingCreated"| cAnalytics
    cBus -->|"BookingUpdated"| cAnalytics
    cBus -->|"BookingCancelled"| cAnalytics

    cRoom -->|"RoomCreated"| cBus
    cRoom -->|"RoomUpdated"| cBus
    cRoom -->|"RoomDeleted"| cBus
    cBus -->|"RoomCreated"| cAnalytics
    cBus -->|"RoomUpdated"| cAnalytics
    cBus -->|"RoomDeleted"| cAnalytics

    cAnalytics -->|"Store analytics records"| cAnalyticsDb
    cNotifications -->|"Track sent notifications"| cNotificationDb
```

### Component Inventory

| Component | Layer | Type | Responsibility |
| --- | --- | --- | --- |
| API Gateway and Load Balancer | Edge | Gateway | Route requests, rate limit, and validate JWTs |
| Authentication Service | Identity | Service and event producer | Authenticate users and publish registration and login events |
| User Service | Business logic | Service and event producer | Create user data from registrations and publish user updates |
| Booking Service | Business logic | Service and event producer | Create, update, and cancel bookings |
| Availability Service | Business logic | Service | Read availability and use the Redis cache |
| Room Service | Business logic | Service and event producer | Create, update, and delete rooms |
| Event Bus | Messaging | Event transport | Deliver domain events to services and consumers |
| Analytics Consumer | Event processing | Consumer | Record user, booking, and room events |
| Notification Consumer | Event processing | Consumer | Send user notifications and track delivery history |
| PostgreSQL Cluster | Data access | Transactional database | Persist core data and enforce concurrent booking writes |
| Redis Availability Cache | Data access | Cache | Reduce repeated availability reads |
| Analytics Database | Data access | Consumer database | Persist analytics records |
| Notification Database | Data access | Consumer database | Persist notification delivery records |
