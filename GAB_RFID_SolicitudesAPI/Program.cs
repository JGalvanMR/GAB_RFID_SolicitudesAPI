using Dapper;
using GAB_RFID_SolicitudesAPI;
using GAB_RFID_SolicitudesAPI.Helpers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Data;
using System.Data.SqlClient;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ========== CONFIGURACIÓN CORS ==========
var allowedOrigins = new[]
{
    "http://gab.mrlucky.com.mx",
    "http://189.206.160.206:82"
};

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()
              .WithExposedHeaders("Authorization");
    });
});

// ========== CONFIGURACIÓN JWT ==========
var jwtKey = builder.Configuration["Jwt:Key"] ?? "x:C:J}GYZ3db%RNAf&!u<)O8!TBo3/9{S^R,g}dc/C-";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "GAB-RFID-API";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "GAB-RFID-Portal";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ========== CONEXIÓN SQL ==========
builder.Services.AddScoped<SqlConnection>(sp =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultSQLServer");
    return new SqlConnection(connectionString);
});

var app = builder.Build();

// ========== MIDDLEWARE PIPELINE ==========
app.UseCors();

app.Use(async (context, next) =>
{
    if (context.Request.Method == "OPTIONS")
    {
        context.Response.StatusCode = 200;
        context.Response.Headers.Add("Access-Control-Allow-Origin", context.Request.Headers["Origin"]);
        context.Response.Headers.Add("Access-Control-Allow-Credentials", "true");
        context.Response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS");
        context.Response.Headers.Add("Access-Control-Allow-Headers", "Authorization, Content-Type, Accept, X-Requested-With");
        context.Response.Headers.Add("Access-Control-Max-Age", "86400");
        await context.Response.CompleteAsync();
        return;
    }

    await next();
});

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}



// ========== ENDPOINTS EXISTENTES ==========

app.MapGet("/", () =>
{
    return Results.Ok(new
    {
        message = "API GAB RFID funcionando",
        cors = "Configurado para http://gab.mrlucky.com.mx",
        timestamp = DateTime.Now
    });
}).AllowAnonymous();

app.MapGet("/api/cors-test", () =>
{
    return Results.Ok(new
    {
        success = true,
        message = "CORS está funcionando correctamente",
        allowedOrigins = allowedOrigins
    });
}).AllowAnonymous();

// LOGIN
app.MapPost("/api/login", async (LoginRequest login, SqlConnection conn, IConfiguration config) =>
{
    try
    {
        var sql = @"SELECT TOP 1 usuario, password_hash, Ubicacion, PortalWeb
                    FROM Tb_RFID_Usuarios
                    WHERE usuario = @usuario
                      AND idEstatus = 1
                      AND PortalWeb = 1";

        var user = await conn.QueryFirstOrDefaultAsync<dynamic>(sql, new
        {
            usuario = login.Usuario
        });

        if (user == null)
            return Results.Unauthorized();

        // Verificar contraseña con hash
        string passwordHash = user.password_hash?.ToString() ?? "";
        if (string.IsNullOrEmpty(passwordHash))
            return Results.Unauthorized();

        if (!PasswordHelper.VerifyPassword(login.Password, passwordHash))
            return Results.Unauthorized();

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, user.usuario.ToString()),
            new Claim("Ubicacion", user.Ubicacion?.ToString() ?? ""),
            new Claim("PortalWeb", "true")
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return Results.Ok(new
        {
            token = tokenString,
            usuario = user.usuario,
            ubicacion = user.Ubicacion
        });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).AllowAnonymous();

// PROVEEDORES
app.MapGet("/api/proveedores", async (SqlConnection conn) =>
{
    try
    {
        var sql = @"SELECT DISTINCT LTRIM(RTRIM(prov_clave)) AS prov_clave,
                           LTRIM(RTRIM(prov_nombre)) AS prov_nombre
                    FROM vwProveedor
                    WHERE prov_clave IN (
                        SELECT prov_clave FROM tb_mstr_recepcion_mp WHERE rmp_fecha >= DATEADD(DAY, -365, GETDATE())
                        UNION
                        SELECT prov_clave FROM tb_mstr_recepcion_pt WHERE rpt_fecha >= DATEADD(DAY, -365, GETDATE())
                        UNION
                        SELECT prov_clave FROM tb_mstr_recepcion_esparrago WHERE rmp_fecha >= DATEADD(DAY, -365, GETDATE())
                    )
                    ORDER BY LTRIM(RTRIM(prov_nombre)) ASC";

        var proveedores = await conn.QueryAsync<ProveedorDto>(sql);
        return Results.Ok(proveedores);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// RANCHOS
app.MapGet("/api/ranchos", async (SqlConnection conn, string provClave) =>
{
    try
    {
        var sql = @"SELECT LTRIM(RTRIM(rch_clave)) AS rch_clave,
                           LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(rch_nombre, CHAR(160), ''), CHAR(9), ''), CHAR(13), ''))) AS rch_nombre
                    FROM vwRanchos
                    WHERE prov_clave = @provClave
                    ORDER BY LTRIM(RTRIM(rch_nombre)) ASC";

        var ranchos = await conn.QueryAsync<RanchoDto>(sql, new { provClave });
        return Results.Ok(ranchos);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// ========== ENDPOINTS DE SOLICITUDES ==========

// 1. CREAR SOLICITUD (ENDOPOINT PORTAL WEB - NUEVO)
app.MapPost("/api/solicitudes/nueva", async (SolicitudCreateDto dto, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name ?? "PORTAL_WEB";

        // Verificar que existe el stored procedure
        var spExists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.ROUTINES WHERE ROUTINE_NAME = 'sp_RFID_SolicitudCajones_Crear'");

        decimal idSolicitud;
        string folioGenerado;

        if (spExists == 0)
        {
            // Si no existe el SP, crear directamente
            var folio = $"SOL-{DateTime.Now:yyyyMMdd}-{new Random().Next(1000, 9999)}";

            var insertSql = @"
                INSERT INTO Tb_RFID_Solicitud_Cajones (
                    Folio, Responsable, Prov_Clave, Ran_Clave, 
                    CantidadSolicitada, Chofer, NoPlataforma, UsuarioSolicita
                ) VALUES (
                    @Folio, @Responsable, @ProvClave, @RanClave,
                    @Cantidad, @Chofer, @NoPlataforma, @Usuario
                );
                SELECT SCOPE_IDENTITY() as IdSolicitud, @Folio as FolioGenerado;";

            var result = await conn.QueryFirstOrDefaultAsync<dynamic>(insertSql, new
            {
                Folio = folio,
                Responsable = dto.Responsable,
                ProvClave = dto.ProvClave,
                RanClave = dto.RanClave,
                Cantidad = dto.Cantidad,
                Chofer = string.IsNullOrEmpty(dto.Chofer) ? null : dto.Chofer,
                NoPlataforma = string.IsNullOrEmpty(dto.NoPlataforma) ? null : dto.NoPlataforma,
                Usuario = usuario
            });

            if (result == null)
                return Results.BadRequest(new ApiResponse(false, "No se pudo crear la solicitud"));

            idSolicitud = (decimal)result.IdSolicitud;
            folioGenerado = result.FolioGenerado;
        }
        else
        {
            // Usar el stored procedure existente
            var parametros = new DynamicParameters();
            parametros.Add("@Responsable", dto.Responsable);
            parametros.Add("@Prov_Clave", dto.ProvClave);
            parametros.Add("@Ran_Clave", dto.RanClave);
            parametros.Add("@CantidadSolicitada", dto.Cantidad);
            parametros.Add("@Chofer", string.IsNullOrEmpty(dto.Chofer) ? null : dto.Chofer);
            parametros.Add("@NoPlataforma", string.IsNullOrEmpty(dto.NoPlataforma) ? null : dto.NoPlataforma);
            parametros.Add("@Usuario", usuario);

            var result = await conn.QueryFirstOrDefaultAsync<dynamic>(
                "sp_RFID_SolicitudCajones_Crear",
                parametros,
                commandType: CommandType.StoredProcedure);

            if (result == null)
                return Results.BadRequest(new ApiResponse(false, "No se pudo crear la solicitud"));

            idSolicitud = (decimal)result.IdSolicitud;
            folioGenerado = result.FolioGenerado;
        }

        // Registrar log de creación (estatus inicial 'S')
        await LogHelper.RegistrarLogSolicitud(
            conn,
            idSolicitud,
            null, // No hay estatus anterior
            "S",
            usuario,
            "Creación de solicitud desde portal web");

        return Results.Ok(new ApiResponse(true, "Solicitud creada exitosamente", new
        {
            IdSolicitud = idSolicitud,
            FolioGenerado = folioGenerado
        }));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new ApiResponse(false, $"Error: {ex.Message}"));
    }
}).RequireAuthorization();

// 2. OBTENER MIS SOLICITUDES (para modal)
app.MapGet("/api/mis-solicitudes", async (HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(usuario))
            return Results.Unauthorized();

        // Verificar que la tabla existe
        var tableExists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Tb_RFID_Solicitud_Cajones'");

        if (tableExists == 0)
            return Results.Ok(new List<SolicitudDto>());

        var sql = @"
            SELECT 
                s.IdSolicitud,
                s.Folio,
                s.FechaSolicitud,
                s.Responsable,
                s.CantidadSolicitada,
                s.CantidadAsignada,
                s.CantidadEntregada,
                s.Prov_Clave AS ProvClave,
                p.prov_nombre AS ProvNombre,
                s.Ran_Clave AS RanClave,
                r.rch_nombre AS RanNombre,
                s.Chofer,
                s.NoPlataforma,
                s.Estatus,
                s.UsuarioSolicita,
                s.Comentarios
            FROM Tb_RFID_Solicitud_Cajones s
            LEFT JOIN vwProveedor p ON s.Prov_Clave = p.prov_clave
            LEFT JOIN vwRanchos r ON s.Prov_Clave = r.prov_clave AND s.Ran_Clave = r.rch_clave
            WHERE s.UsuarioSolicita = @Usuario
            ORDER BY s.FechaSolicitud DESC";

        var solicitudes = await conn.QueryAsync<SolicitudDto>(sql, new { Usuario = usuario });
        return Results.Ok(solicitudes);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// 3. OBTENER TODAS LAS SOLICITUDES (para admin o vista general)
app.MapGet("/api/solicitudes", async (SqlConnection conn) =>
{
    try
    {
        var tableExists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Tb_RFID_Solicitud_Cajones'");

        if (tableExists == 0)
            return Results.Ok(new List<SolicitudDto>());

        var sql = @"
            SELECT 
                s.IdSolicitud,
                s.Folio,
                s.FechaSolicitud,
                s.Responsable,
                s.CantidadSolicitada,
                s.CantidadAsignada,
                s.CantidadEntregada,
                s.Prov_Clave AS ProvClave,
                p.prov_nombre AS ProvNombre,
                s.Ran_Clave AS RanClave,
                r.rch_nombre AS RanNombre,
                s.Chofer,
                s.NoPlataforma,
                s.Estatus,
                s.UsuarioSolicita,
                s.Comentarios
            FROM Tb_RFID_Solicitud_Cajones s
            LEFT JOIN vwProveedor p ON s.Prov_Clave = p.prov_clave
            LEFT JOIN vwRanchos r ON s.Prov_Clave = r.prov_clave AND s.Ran_Clave = r.rch_clave
            ORDER BY s.FechaSolicitud DESC";

        var solicitudes = await conn.QueryAsync<SolicitudDto>(sql);
        return Results.Ok(solicitudes);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// 4. ACTUALIZAR SOLICITUD (EDITAR CHOFER O PLATAFORMA)
app.MapPut("/api/solicitudes/{id:decimal}", async (decimal id, SolicitudUpdateDto dto, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(usuario))
            return Results.Unauthorized();

        // Obtener la solicitud actual
        var solicitud = await conn.QueryFirstOrDefaultAsync<dynamic>(
            "SELECT IdSolicitud, UsuarioSolicita, Estatus, Chofer, NoPlataforma FROM Tb_RFID_Solicitud_Cajones WHERE IdSolicitud = @Id",
            new { Id = id });

        if (solicitud == null)
            return Results.NotFound(new ApiResponse(false, "Solicitud no encontrada"));

        // Verificar que el usuario sea el dueño de la solicitud
        if (solicitud.UsuarioSolicita != usuario)
            return Results.Unauthorized();

        // Solo permitir edición si está en estado 'S' (Solicitada)
        if (solicitud.Estatus.ToString() != "S")
            return Results.BadRequest(new ApiResponse(false, "No se puede editar una solicitud que ya fue procesada"));

        // Validar campo a actualizar
        if (dto.Campo != "Chofer" && dto.Campo != "NoPlataforma")
            return Results.BadRequest(new ApiResponse(false, "Solo se pueden editar los campos Chofer y NoPlataforma"));

        // Obtener valor anterior
        string valorAnterior = dto.Campo == "Chofer"
            ? solicitud.Chofer?.ToString()
            : solicitud.NoPlataforma?.ToString();

        // Actualizar el campo específico
        var sql = $"UPDATE Tb_RFID_Solicitud_Cajones SET {dto.Campo} = @Valor WHERE IdSolicitud = @Id";
        var rowsAffected = await conn.ExecuteAsync(sql, new
        {
            Valor = string.IsNullOrEmpty(dto.Valor) ? null : dto.Valor.Trim(),
            Id = id
        });

        if (rowsAffected == 0)
            return Results.NotFound(new ApiResponse(false, "No se pudo actualizar la solicitud"));

        return Results.Ok(new ApiResponse(true, "Solicitud actualizada exitosamente"));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new ApiResponse(false, ex.Message));
    }
}).RequireAuthorization();

// 5. OBTENER SOLICITUD POR ID
app.MapGet("/api/solicitudes/{id:decimal}", async (decimal id, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(usuario))
            return Results.Unauthorized();

        var tableExists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Tb_RFID_Solicitud_Cajones'");

        if (tableExists == 0)
            return Results.NotFound(new ApiResponse(false, "Solicitud no encontrada"));

        var sql = @"
            SELECT 
                s.IdSolicitud,
                s.Folio,
                s.FechaSolicitud,
                s.Responsable,
                s.CantidadSolicitada,
                s.CantidadAsignada,
                s.CantidadEntregada,
                s.Prov_Clave AS ProvClave,
                p.prov_nombre AS ProvNombre,
                s.Ran_Clave AS RanClave,
                r.rch_nombre AS RanNombre,
                s.Chofer,
                s.NoPlataforma,
                s.Estatus,
                s.UsuarioSolicita,
                s.Comentarios
            FROM Tb_RFID_Solicitud_Cajones s
            LEFT JOIN vwProveedor p ON s.Prov_Clave = p.prov_clave
            LEFT JOIN vwRanchos r ON s.Prov_Clave = r.prov_clave AND s.Ran_Clave = r.rch_clave
            WHERE s.IdSolicitud = @Id";

        var solicitud = await conn.QueryFirstOrDefaultAsync<SolicitudDto>(sql, new
        {
            Id = id
        });

        if (solicitud == null)
            return Results.NotFound(new ApiResponse(false, "Solicitud no encontrada"));

        return Results.Ok(solicitud);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// 6. OBTENER LOG DE UNA SOLICITUD
app.MapGet("/api/solicitudes/{id:decimal}/log", async (decimal id, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(usuario))
            return Results.Unauthorized();

        // Verificar que existe la tabla de log
        var tablaExiste = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Tb_RFID_Solicitud_Log'");

        if (tablaExiste == 0)
            return Results.Ok(new List<SolicitudLogDto>());

        // Verificar que el usuario tiene acceso a la solicitud
        var solicitudExiste = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Tb_RFID_Solicitud_Cajones WHERE IdSolicitud = @Id AND UsuarioSolicita = @Usuario",
            new { Id = id, Usuario = usuario });

        if (solicitudExiste == 0)
            return Results.NotFound(new ApiResponse(false, "Solicitud no encontrada o sin acceso"));

        var sql = @"
            SELECT 
                IdLog,
                IdSolicitud,
                EstatusAnterior,
                EstatusNuevo,
                Usuario,
                FechaCambio,
                Comentarios
            FROM Tb_RFID_Solicitud_Log
            WHERE IdSolicitud = @Id
            ORDER BY FechaCambio DESC";

        var logs = await conn.QueryAsync<SolicitudLogDto>(sql, new { Id = id });
        return Results.Ok(logs);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error interno: {ex.Message}");
    }
}).RequireAuthorization();

// 7. CAMBIAR ESTATUS DE SOLICITUD (para admin/sistema)
app.MapPut("/api/solicitudes/{id:decimal}/estatus", async (decimal id, string nuevoEstatus, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(usuario))
            return Results.Unauthorized();

        // Validar estatus
        var estatusValidos = new[] { 'S', 'A', 'E', 'C', 'R', 'P' };
        if (string.IsNullOrEmpty(nuevoEstatus) || nuevoEstatus.Length != 1 || !estatusValidos.Contains(nuevoEstatus[0]))
            return Results.BadRequest(new ApiResponse(false, "Estatus inválido. Valores válidos: S, A, E, C, R, P"));

        // Obtener solicitud actual
        var solicitud = await conn.QueryFirstOrDefaultAsync<dynamic>(
            "SELECT IdSolicitud, Estatus FROM Tb_RFID_Solicitud_Cajones WHERE IdSolicitud = @Id",
            new { Id = id });

        if (solicitud == null)
            return Results.NotFound(new ApiResponse(false, "Solicitud no encontrada"));

        string estatusAnterior = solicitud.Estatus?.ToString();

        // No permitir cambiar al mismo estatus
        if (estatusAnterior == nuevoEstatus)
            return Results.BadRequest(new ApiResponse(false, "La solicitud ya tiene este estatus"));

        // Actualizar estatus
        var updateSql = "UPDATE Tb_RFID_Solicitud_Cajones SET Estatus = @Estatus WHERE IdSolicitud = @Id";
        var rowsAffected = await conn.ExecuteAsync(updateSql, new
        {
            Estatus = nuevoEstatus,
            Id = id
        });

        if (rowsAffected == 0)
            return Results.NotFound(new ApiResponse(false, "No se pudo actualizar el estatus"));

        // Registrar en el log de cambios de estatus
        await LogHelper.RegistrarLogSolicitud(
            conn,
            id,
            estatusAnterior,
            nuevoEstatus,
            usuario,
            $"Cambio de estatus: {estatusAnterior} → {nuevoEstatus}");

        return Results.Ok(new ApiResponse(true, "Estatus actualizado exitosamente"));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new ApiResponse(false, ex.Message));
    }
}).RequireAuthorization();

// 8. CREAR SOLICITUD (endpoint original para compatibilidad)
app.MapPost("/api/solicitudes", async (SolicitudCreateDto dto, HttpContext context, SqlConnection conn) =>
{
    try
    {
        var usuario = context.User.Identity?.Name ?? "PORTAL_WEB";

        // Misma lógica que /api/solicitudes/nueva
        var folio = $"SOL-{DateTime.Now:yyyyMMdd}-{new Random().Next(1000, 9999)}";

        var insertSql = @"
            INSERT INTO Tb_RFID_Solicitud_Cajones (
                Folio, Responsable, Prov_Clave, Ran_Clave, 
                CantidadSolicitada, Chofer, NoPlataforma, UsuarioSolicita
            ) VALUES (
                @Folio, @Responsable, @ProvClave, @RanClave,
                @Cantidad, @Chofer, @NoPlataforma, @Usuario
            );
            SELECT SCOPE_IDENTITY() as IdSolicitud, @Folio as FolioGenerado;";

        var result = await conn.QueryFirstOrDefaultAsync<dynamic>(insertSql, new
        {
            Folio = folio,
            Responsable = dto.Responsable,
            ProvClave = dto.ProvClave,
            RanClave = dto.RanClave,
            Cantidad = dto.Cantidad,
            Chofer = string.IsNullOrEmpty(dto.Chofer) ? null : dto.Chofer,
            NoPlataforma = string.IsNullOrEmpty(dto.NoPlataforma) ? null : dto.NoPlataforma,
            Usuario = usuario
        });

        if (result == null)
            return Results.BadRequest(new ApiResponse(false, "No se pudo crear la solicitud"));

        var idSolicitud = (decimal)result.IdSolicitud;
        var folioGenerado = result.FolioGenerado;

        // Registrar log de creación
        await LogHelper.RegistrarLogSolicitud(
            conn,
            idSolicitud,
            null,
            "S",
            usuario,
            "Creación de solicitud (endpoint legacy)");

        return Results.Ok(new ApiResponse(true, "Solicitud creada", new
        {
            IdSolicitud = idSolicitud,
            FolioGenerado = folioGenerado
        }));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new ApiResponse(false, ex.Message));
    }
}).RequireAuthorization();



app.Run();