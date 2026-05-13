# Clinic Appointment Management System

![.NET](https://img.shields.io/badge/.NET-8.0-blue)
![Language](https://img.shields.io/badge/Language-C%23-purple)
![Architecture](https://img.shields.io/badge/Architecture-MVC-green)
![License](https://img.shields.io/badge/License-MIT-yellow)

## 📋 Overview

The **Clinic Appointment Management System** is a comprehensive ASP.NET Core MVC web application designed to streamline healthcare appointment booking and management. It enables patients to register, log in, and book appointments with various medical departments while providing administrators with tools to manage appointments and patient information.

### Key Highlights

- 🔐 **Secure Authentication** with password complexity validation
- 📅 **Dynamic Scheduling** to prevent double bookings
- 📧 **Email Notifications** via background workers
- 🔍 **Full-text Search** powered by Elasticsearch
- ⚡ **Caching Layer** with Redis for performance
- 📬 **Message Queue** support via RabbitMQ
- 📱 **Responsive Design** with Kendo Components
- 👥 **Role-based Access Control** (Patient, Admin)

---

## 🏗️ Technology Stack

### Backend

- **Framework**: ASP.NET Core 8.0 MVC
- **Language**: C# 12
- **Database**: PostgreSQL (Neon)
- **ORM**: ADO.NET with Npgsql

### Caching & Performance

- **Cache**: Redis (Cloud-based)
- **Search**: Elasticsearch 8.x
- **Message Queue**: RabbitMQ

### Authentication & Security

- **Password Hashing**: BCrypt.Net-Next
- **Session Management**: ASP.NET Core Session
- **Email Service**: MailKit

### Frontend

- **UI Framework**: Kendo Components
- **Styling**: Custom CSS
- **Scripts**: jQuery, jQuery Validation

---

## 📦 Project Structure

```
Clinic_Appointment_Management/
├── MVC/
│   ├── Controllers/              # MVC Controllers
│   │   ├── AuthController.cs     # Authentication (Login/Register)
│   │   ├── UserController.cs     # Patient operations
│   │   ├── AdminManager.cs       # Admin operations
│   │   ├── ProfileController.cs  # Profile management
│   │   └── HomeController.cs     # Home page
│   │
│   ├── Models/                   # Data Models
│   │   ├── PatientModel.cs       # Patient entity
│   │   ├── AppointmentModel.cs   # Appointment entity
│   │   ├── DepartmentModel.cs    # Department entity
│   │   ├── LoginModel.cs         # Login request model
│   │   ├── StateModel.cs         # State reference
│   │   ├── CityModel.cs          # City reference
│   │   └── ...
│   │
│   ├── Views/                    # Razor Views
│   │   ├── Auth/                 # Authentication views
│   │   ├── User/                 # Patient dashboard views
│   │   ├── Admin/                # Admin panel views
│   │   ├── Profile/              # Profile management views
│   │   └── Shared/               # Shared layouts & components
│   │
│   ├── BAL/                      # Business Logic Layer
│   │   ├── AuthHelper.cs         # Auth operations
│   │   ├── UserHelper.cs         # User operations
│   │   ├── ProfileHelper.cs      # Profile operations
│   │   └── AdminHelper.cs        # Admin operations
│   │
│   ├── Services/                 # Application Services
│   │   ├── EmailService.cs       # Email operations
│   │   ├── EmailWorker.cs        # Background email worker
│   │   ├── RabbitMQService.cs    # Message queue service
│   │   ├── NotificationConsumer.cs  # Message consumer
│   │   ├── RedisServices.cs      # Caching service
│   │   ├── ElasticsearchService.cs  # Search service
│   │   └── CacheKeys.cs          # Cache key constants
│   │
│   ├── wwwroot/                  # Static Files
│   │   ├── css/                  # Stylesheets
│   │   ├── js/                   # Client-side scripts
│   │   ├── lib/                  # Client libraries
│   │   └── photos/               # User profile photos
│   │
│   ├── Properties/
│   │   └── launchSettings.json   # Launch configuration
│   │
│   ├── Program.cs                # Application entry point & DI setup
│   ├── MVC.csproj               # Project file
│   ├── appsettings.json         # Configuration
│   └── appsettings.Development.json
```

---

## 🗄️ Database Schema

### Patient Table

| Field       | Type         | Constraints                 |
| ----------- | ------------ | --------------------------- |
| `PatientId` | INT          | Primary Key, Auto-increment |
| `Name`      | VARCHAR(255) | NOT NULL                    |
| `Email`     | VARCHAR(255) | NOT NULL, UNIQUE            |
| `Password`  | VARCHAR(255) | NOT NULL (Encrypted)        |
| `Gender`    | VARCHAR(10)  | NOT NULL                    |
| `Mobile`    | VARCHAR(15)  | NOT NULL                    |
| `State`     | VARCHAR(100) | NOT NULL                    |
| `City`      | VARCHAR(100) | NOT NULL                    |
| `Image`     | VARCHAR(255) | NULLABLE                    |
| `Role`      | VARCHAR(50)  | DEFAULT 'Patient'           |
| `CreatedAt` | TIMESTAMP    | DEFAULT CURRENT_TIMESTAMP   |

### Department Table (Pre-filled)

| DepartmentId | Department Name  |
| ------------ | ---------------- |
| 1            | General Medicine |
| 2            | Pediatrics       |
| 3            | Orthopedics      |

### Appointment Table

| Field           | Type                       | Constraints                 |
| --------------- | -------------------------- | --------------------------- |
| `AppointmentId` | INT                        | Primary Key, Auto-increment |
| `PatientId`     | INT                        | Foreign Key → Patient       |
| `DepartmentId`  | INT                        | Foreign Key → Department    |
| `Date`          | DATE                       | NOT NULL                    |
| `Time`          | TIME                       | NOT NULL                    |
| `Status`        | VARCHAR(20)                | DEFAULT 'Pending'           |
| `CreatedAt`     | TIMESTAMP                  | DEFAULT CURRENT_TIMESTAMP   |
| **UNIQUE**      | (DepartmentId, Date, Time) | Prevents double-booking     |

---

## ✨ Key Features

### 👤 User Management

#### Registration

- Email uniqueness validation
- Gender selection with radio buttons
- State and City dependent dropdown selection
- **Password Complexity Requirements**:
  - Minimum 8 characters
  - At least 1 uppercase letter (A-Z)
  - At least 1 lowercase letter (a-z)
  - At least 1 digit (0-9)
  - At least 1 special character (!@#$%^&\*)
- Profile picture upload (optional)

#### Login

- Email and password authentication
- Session management (30-minute idle timeout)
- Secure session handling
- Password complexity validation enforcement

### 📅 Appointment Management

#### Booking

- Select department (General Medicine, Pediatrics, Orthopedics)
- Choose available date and time slots
- **Prevents double-booking** within same department
- Real-time availability checking

#### Operations

- View all booked appointments
- Reschedule appointments
- Cancel appointments
- Appointment status tracking (Pending, Confirmed, Canceled)

### 👤 Profile Management

- Update patient details (name, mobile, state, city, gender)
- Change profile picture
- **Restrictions**: Email and password cannot be changed via profile update
- View personal appointment history

### 📊 Admin Panel

- View all patients
- View all appointments across departments
- Manage appointment statuses
- Patient information management
- Appointment analytics

---

## 🚀 Getting Started

### Prerequisites

- **.NET 8.0 SDK** or later
- **PostgreSQL 12+** or access to Neon PostgreSQL service
- **Redis** instance (cloud or local)
- **RabbitMQ** instance (cloud or local)
- **Elasticsearch 8.x** instance
- **SMTP Server** credentials (Gmail or similar)

### Installation

1. **Clone the repository**

   ```bash
   git clone https://github.com/yourusername/clinic-appointment-management.git
   cd Clinic_Appointment_Management
   ```

2. **Install dependencies**

   ```bash
   cd MVC
   dotnet restore
   ```

3. **Configure application settings**
   - Update `appsettings.json` with your credentials:

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Your PostgreSQL connection string"
     },
     "EmailSettings": {
       "SmtpServer": "smtp.gmail.com",
       "SmtpPort": 587,
       "SmtpUser": "your-email@gmail.com",
       "SmtpPass": "your-app-password"
     },
     "RabbitMQ": {
       "Host": "your-rabbitmq-host",
       "Port": 5672,
       "Username": "username",
       "Password": "password",
       "VirtualHost": "vhost"
     }
   }
   ```

4. **Build the project**

   ```bash
   dotnet build
   ```

5. **Run migrations** (if applicable)

   ```bash
   dotnet ef database update
   ```

6. **Run the application**

   ```bash
   dotnet run
   ```

   The application will be available at: `https://localhost:5001`

---

## ⚙️ Configuration

### Environment Variables

Create an `appsettings.Development.json` for local development:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost; Database=clinic; Username=postgres; Password=yourpassword;"
  },
  "EmailSettings": {
    "SmtpServer": "smtp.gmail.com",
    "SmtpPort": 587,
    "SmtpUser": "your-email@gmail.com",
    "SmtpPass": "your-app-password"
  },
  "RabbitMQ": {
    "Host": "localhost",
    "Port": 5672,
    "Username": "guest",
    "Password": "guest",
    "VirtualHost": "/"
  },
  "Redis": {
    "Host": "localhost",
    "Port": 6379
  },
  "Elasticsearch": {
    "Nodes": ["http://localhost:9200"]
  }
}
```

---

## 🏃 Running the Application

### Development Mode

```bash
dotnet run
```

### Watch Mode (with auto-reload)

```bash
dotnet watch run
```

### Build

```bash
dotnet build
```

### Publish

```bash
dotnet publish -c Release -o ./publish
```

---

## 🔑 API Endpoints

### Authentication

- `GET /Auth/Register` - Registration form
- `POST /Auth/Register` - Register new patient
- `GET /Auth/Login` - Login form
- `POST /Auth/Login` - Authenticate patient
- `GET /Auth/Logout` - Logout patient

### User (Patient)

- `GET /User/Dashboard` - Patient dashboard
- `GET /User/BookAppointment` - Appointment booking form
- `POST /User/BookAppointment` - Create new appointment
- `GET /User/MyAppointments` - View appointments
- `POST /User/RescheduleAppointment` - Update appointment
- `POST /User/CancelAppointment` - Cancel appointment

### Profile

- `GET /Profile/Profile` - View profile
- `POST /Profile/UpdateProfile` - Update patient profile

### Admin

- `GET /Admin/Dashboard` - Admin dashboard
- `GET /Admin/AllPatients` - View all patients
- `GET /Admin/AllAppointments` - View all appointments

---

## 🔐 Security Features

✅ **Password Complexity Validation**

- Enforced during registration and updates
- Regex pattern validation

✅ **Password Hashing**

- BCrypt.Net-Next for secure hashing
- One-way encryption

✅ **Session Management**

- Secure session cookies (HttpOnly)
- 30-minute idle timeout
- Automatic logout

✅ **Email Validation**

- Unique email enforcement
- Format validation

✅ **SQL Injection Prevention**

- Parameterized queries with Npgsql

✅ **HTTPS**

- Enabled by default in production

---

## 📧 Email Notifications

The system uses **RabbitMQ** for asynchronous email delivery:

### Trigger Events

- User registration (welcome email)
- Appointment booking confirmation
- Appointment reschedule notification
- Appointment cancellation notice
- Password reset requests (if applicable)

### Background Services

- **EmailWorker**: Processes email tasks from the queue
- **NotificationConsumer**: Handles system notifications

---

## 🔍 Search & Caching

### Redis Caching

- Department list caching
- Patient session caching
- Appointment availability caching
- Reduces database queries

### Elasticsearch Integration

- Full-text search on appointments
- Patient record indexing
- Real-time appointment search
- Aggregation and analytics support

---

## 🛠️ Development Workflow

### Build & Test

```bash
# Build solution
dotnet build

# Run tests (if applicable)
dotnet test

# Watch mode
dotnet watch run
```

### Database Operations

```bash
# Create migration
dotnet ef migrations add MigrationName

# Update database
dotnet ef database update

# Rollback migration
dotnet ef database update PreviousMigrationName
```

---

## 📚 Dependencies

### NuGet Packages

- `BCrypt.Net-Next` (4.1.0) - Password hashing
- `Elastic.Clients.Elasticsearch` (8.\*) - Search engine
- `MailKit` (4.3.0) - Email service
- `Npgsql` (10.0.1) - PostgreSQL driver
- `RabbitMQ.Client` (6.8.1) - Message broker
- `StackExchange.Redis` (2.12.1) - Caching

---

## 🐛 Troubleshooting

### Connection Issues

- **PostgreSQL**: Verify connection string and firewall rules
- **Redis**: Check Redis instance is running and accessible
- **RabbitMQ**: Confirm RabbitMQ service is active
- **Elasticsearch**: Ensure Elasticsearch cluster is healthy

### Email Not Sending

- Verify SMTP credentials in appsettings.json
- Check Gmail App Password (not regular password)
- Enable "Less secure app access" if using Gmail
- Review Email Worker logs

### Appointment Double-Booking

- Check unique constraint on (DepartmentId, Date, Time)
- Verify TimeZone handling
- Clear Redis cache if needed

---

## 📊 System Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    User/Admin Interface                      │
│                   (Razor Views + Kendo UI)                   │
└────────────────────────┬────────────────────────────────────┘
                         │
┌────────────────────────▼────────────────────────────────────┐
│                  MVC Controllers                             │
│  (Auth, User, Admin, Profile, Home)                          │
└────────────────────────┬────────────────────────────────────┘
                         │
┌────────────────────────▼────────────────────────────────────┐
│              Business Logic Layer (BAL)                      │
│  (AuthHelper, UserHelper, ProfileHelper, AdminHelper)        │
└────────────────────────┬────────────────────────────────────┘
                         │
         ┌───────────────┼───────────────┐
         │               │               │
    ┌────▼──────┐  ┌────▼──────┐  ┌────▼──────┐
    │ PostgreSQL│  │   Redis   │  │RabbitMQ   │
    │ Database  │  │  Cache    │  │Queue      │
    └───────────┘  └───────────┘  └────┬──────┘
                                        │
                     ┌──────────────────┼──────────────────┐
                     │                  │                  │
                ┌────▼────┐      ┌──────▼──────┐    ┌─────▼─────┐
                │  Email  │      │Notification │    │Elasticsearch
                │ Worker  │      │ Consumer    │    │   Search
                └─────────┘      └─────────────┘    └───────────┘
```

---

## 📝 License

This project is licensed under the MIT License - see the LICENSE file for details.

---

## 👥 Contributing

Contributions are welcome! Please follow these steps:

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit your changes (`git commit -m 'Add AmazingFeature'`)
4. Push to the branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

---

## 📧 Support

For questions, issues, or suggestions, please:

- Open an [Issue](https://github.com/yourusername/clinic-appointment-management/issues)
- Contact the development team
- Check existing documentation

---

## 🎯 Roadmap

- [ ] SMS notifications for appointments
- [ ] Multi-language support
- [ ] Video consultation integration
- [ ] Doctor availability calendar
- [ ] Patient prescription management
- [ ] Mobile app (iOS/Android)
- [ ] Advanced analytics dashboard
- [ ] Payment gateway integration

---

## 📄 Document Information

**Project**: Clinic Appointment Management System  
**Version**: 1.0.0  
**Framework**: ASP.NET Core 8.0 MVC  
**Database**: PostgreSQL  
**Last Updated**: May 13, 2026

---

**Made with ❤️ by the Development Team**
