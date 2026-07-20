# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

GAB_RFID_SolicitudesAPI is a .NET 9.0 ASP.NET Core Web API for managing RFID access request solicitations. It provides endpoints for authentication, provider/ranch lookups, and CRUD operations for solicitudes (requests).

## Architecture

**Technology Stack:**
- .NET 9.0 with minimal API pattern
- Dapper for data access
- SQL Server (System.Data.SqlClient)
- JWT Bearer authentication
- Swagger/OpenAPI for documentation

**Key Components:**
- `Program.cs` - Main application file with all endpoint definitions (600+ lines)
- `DTOs.cs` - Request/response data transfer objects
- `LogHelper.cs` - Static class for audit logging
- `appsettings.json` - Configuration with connection strings and JWT settings

**Database:**
- SQL Server at `189.206.160.206,2352`
- Database: `GAB_Irapuato`
- Main tables: `Tb_RFID_Usuarios`, `Tb_RFID_Solicitud_Cajones`, `Tb_RFID_Solicitud_Log`
- Views: `vwProveedor`, `vwRanchos`
- Stored procedure: `sp_RFID_SolicitudCajones_Crear`

## API Endpoints

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | /api/login | No | Authenticate and get JWT token |
| GET | /api/proveedores | Yes | List providers (last 365 days) |
| GET | /api/ranchos | Yes | List ranchos by provider |
| POST | /api/solicitudes/nueva | Yes | Create new solicitud |
| GET | /api/mis-solicitudes | Yes | Get user's solicitutes |
| GET | /api/solicitudes | Yes | Get all solicitutes |
| PUT | /api/solicitudes/{id} | Yes | Update solicitud (Chofer/NoPlataforma) |
| GET | /api/solicitudes/{id} | Yes | Get solicitud by ID |
| GET | /api/solicitudes/{id}/log | Yes | Get solicitud audit log |
| PUT | /api/solicitudes/{id}/estatus | Yes | Change solicitud status |

**Solicitud Statuses:** S=Solicitada, A=Asignada, E=Entregada, C=Cerrada, R=Rechazada, P=Pendiente

## Common Commands

```bash
# Build and run
dotnet run --project GAB_RFID_SolicitudesAPI/GAB_RFID_SolicitudesAPI.csproj

# Run tests (if added)
dotnet test

# Build
dotnet build GAB_RFID_SolicitudesAPI/GAB_RFID_SolicitudesAPI.csproj
```

The API runs on `http://localhost:5218` in development mode.

## Important Notes

- CORS is configured to allow `http://gab.mrlucky.com.mx` and `http://189.206.160.206:82`
- JWT tokens expire in 8 hours
- The API uses implicit usings and nullable reference types
- Audit logging is auto-created if `Tb_RFID_Solicitud_Log` table doesn't exist
