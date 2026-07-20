-- ===========================================================
-- MIGRACIÓN: Convertir passwords a hash PBKDF2
-- ===========================================================
-- INSTRUCCIONES:
-- 1. Ejecutar este script en SQL Server para preparar la tabla
-- 2. Luego ejecutar el script de C# para convertir los hashes
-- ===========================================================

-- Paso 1: Renombrar columna existente
-- Nota: Comentar este paso si ya se ejecutó anteriormente
/*
ALTER TABLE Tb_RFID_Usuarios
RENAME COLUMN password TO password_old;
*/

-- Paso 2: Agregar nueva columna para el hash
IF NOT EXISTS (SELECT 1 FROM SYS.COLUMNS WHERE OBJECT_ID = OBJECT_ID('Tb_RFID_Usuarios') AND NAME = 'password_hash')
BEGIN
    ALTER TABLE Tb_RFID_Usuarios
    ADD password_hash VARCHAR(300)
END

-- Paso 3: Agregar columna para indicar si necesita rehash
IF NOT EXISTS (SELECT 1 FROM SYS.COLUMNS WHERE OBJECT_ID = OBJECT_ID('Tb_RFID_Usuarios') AND NAME = 'password_needs_rehash')
BEGIN
    ALTER TABLE Tb_RFID_Usuarios
    ADD password_needs_rehash BIT DEFAULT 0
END

-- Paso 4: Migrar passwords existentes (ejecutar en C#):
/*
using (var conn = new SqlConnection(connectionString))
{
    var users = await conn.QueryAsync<dynamic>(
        "SELECT usuario, password_old FROM Tb_RFID_Usuarios WHERE password_old IS NOT NULL");

    foreach (var user in users)
    {
        var passwordHash = PasswordHelper.HashPassword(user.password_old.ToString());
        await conn.ExecuteAsync(
            "UPDATE Tb_RFID_Usuarios SET password_hash = @Hash, password_needs_rehash = 0 WHERE usuario = @Usuario",
            new { Hash = passwordHash, Usuario = user.usuario });
    }
}
*/

-- Paso 5: Eliminar columna antigua (después de verificar que todo funciona)
/*
ALTER TABLE Tb_RFID_Usuarios
DROP COLUMN password_old;
*/

