// ========== DTOs ==========
public record LoginRequest(string Usuario, string Password);
public record ProveedorDto(string prov_clave, string prov_nombre);
public record RanchoDto(string rch_clave, string rch_nombre);

// DTO para crear solicitud (compatible con web)
public record SolicitudCreateDto(
    string Responsable,
    int Cantidad,
    string ProvClave,
    string RanClave,
    string? Chofer,
    string? NoPlataforma
);

// DTO para actualizar solicitud
public record SolicitudUpdateDto(string Campo, string Valor);

// DTO para respuesta de solicitud
public record SolicitudDto(
    decimal IdSolicitud,
    string Folio,
    DateTime? FechaSolicitud,
    string Responsable,
    int CantidadSolicitada,
    int? CantidadAsignada,
    int? CantidadEntregada,
    string ProvClave,
    string? ProvNombre,
    string RanClave,
    string? RanNombre,
    string? Chofer,
    string? NoPlataforma,
    string Estatus,
    string UsuarioSolicita,
    string? Comentarios
);

// DTO para log de auditoría
public record SolicitudLogDto(
    decimal IdLog,
    decimal IdSolicitud,
    string? EstatusAnterior,
    string EstatusNuevo,
    string Usuario,
    DateTime? FechaCambio,
    string? Comentarios
);

// ========== RESPUESTA API ==========
public class ApiResponse
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public object? Data { get; set; }

    public ApiResponse(bool success, string message, object? data = null)
    {
        Success = success;
        Message = message;
        Data = data;
    }
}