using Dapper;
using System.Data.SqlClient;

namespace GAB_RFID_SolicitudesAPI
{
    // ========== FUNCIÓN PARA REGISTRAR LOG ==========
    public static class LogHelper
    {
        public static async Task RegistrarLogSolicitud(
            SqlConnection conn,
            decimal idSolicitud,
            string estatusAnterior,
            string estatusNuevo,
            string usuario,
            string? comentarios = null)
        {
            try
            {
                // Verificar si existe la tabla de log
                var tablaExiste = await conn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Tb_RFID_Solicitud_Log'");

                if (tablaExiste == 0)
                {
                    // Crear la tabla si no existe
                    await conn.ExecuteAsync(@"
                    CREATE TABLE Tb_RFID_Solicitud_Log(
                        IdLog NUMERIC(18,0) IDENTITY(1,1) PRIMARY KEY,
                        IdSolicitud NUMERIC(18,0) NOT NULL,
                        EstatusAnterior CHAR(1) NULL,
                        EstatusNuevo CHAR(1) NOT NULL,
                        Usuario VARCHAR(10) NOT NULL,
                        FechaCambio DATETIME DEFAULT GETDATE(),
                        Comentarios VARCHAR(500) NULL
                    )");
                }

                var sql = @"
                INSERT INTO Tb_RFID_Solicitud_Log 
                (IdSolicitud, EstatusAnterior, EstatusNuevo, Usuario, Comentarios)
                VALUES (@IdSolicitud, @EstatusAnterior, @EstatusNuevo, @Usuario, @Comentarios)";

                await conn.ExecuteAsync(sql, new
                {
                    IdSolicitud = idSolicitud,
                    EstatusAnterior = string.IsNullOrEmpty(estatusAnterior) ? null : estatusAnterior,
                    EstatusNuevo = estatusNuevo,
                    Usuario = usuario,
                    Comentarios = comentarios
                });
            }
            catch (Exception ex)
            {
                // No lanzamos excepción para no interrumpir el flujo principal
                Console.WriteLine($"⚠️ Error al registrar log: {ex.Message}");
            }
        }
    }
}
