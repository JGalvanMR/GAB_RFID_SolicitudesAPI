📦 Nombre del Módulo: GAB_RFID_SolicitudesAPI

## 🧭 Propósito

API REST construida en ASP.NET Core 9 (Minimal APIs) que expone servicios para el portal web de Mr. Lucky (`http://gab.mrlucky.com.mx`). Su función es gestionar el ciclo de vida de "Solicitudes de Cajones" identificadas con RFID: autenticación de usuarios del portal, consulta de catálogos (proveedores y ranchos), creación de solicitudes, edición de campos específicos, consulta de solicitudes individuales o por usuario, y registro de auditoría (log) de cambios de estatus.

## ⚙️ Responsabilidades

- Autenticar usuarios contra la tabla `Tb_RFID_Usuarios` y emitir un token JWT (`POST /api/login`).
- Exponer catálogo de proveedores activos en los últimos 365 días, cruzando tres tablas de recepción (`GET /api/proveedores`).
- Exponer catálogo de ranchos asociados a un proveedor (`GET /api/ranchos`).
- Crear solicitudes de cajones, generando un folio único, con dos endpoints funcionalmente equivalentes (`POST /api/solicitudes/nueva` y `POST /api/solicitudes` legacy).
- Detectar dinámicamente si existe un stored procedure (`sp_RFID_SolicitudCajones_Crear`) y usarlo si está disponible; si no, insertar directamente en la tabla.
- Listar solicitudes del usuario autenticado (`GET /api/mis-solicitudes`).
- Listar todas las solicitudes del sistema sin filtro de propietario (`GET /api/solicitudes`).
- Consultar el detalle de una solicitud por ID (`GET /api/solicitudes/{id}`).
- Editar de forma restringida los campos `Chofer` o `NoPlataforma` de una solicitud propia, solo si está en estatus `S` (`PUT /api/solicitudes/{id}`).
- Cambiar el estatus de una solicitud entre un conjunto de valores válidos (`PUT /api/solicitudes/{id}/estatus`).
- Consultar el historial de cambios de estatus de una solicitud (`GET /api/solicitudes/{id}/log`).
- Registrar automáticamente cada creación o cambio de estatus en la tabla de auditoría `Tb_RFID_Solicitud_Log`, creando la tabla si no existe.
- Configurar CORS para dos orígenes específicos y manejar manualmente las peticiones `OPTIONS` (preflight).

## 🔄 Flujo de Funcionamiento

1. **Arranque (`Program.cs`)**: se configura CORS para los orígenes `http://gab.mrlucky.com.mx` y `http://189.206.160.206:82`, autenticación JWT Bearer (con clave, issuer y audience tomados de configuración o, si no existen, de valores hardcodeados en el propio código), Swagger (solo en desarrollo) y una conexión `SqlConnection` con ciclo de vida `Scoped` construida a partir de la cadena `DefaultSQLServer`.
2. **Middleware**: antes de la autenticación, un middleware personalizado intercepta cualquier petición `OPTIONS` y responde manualmente con cabeceras CORS, sin pasar por el resto del pipeline.
3. **Login**: el endpoint `/api/login` ejecuta una consulta SQL parametrizada contra `Tb_RFID_Usuarios` filtrando por usuario, password, `idEstatus = 1` y `PortalWeb = 1`; si hay coincidencia, genera un JWT con claims de nombre de usuario y ubicación, válido 8 horas.
4. **Catálogos**: `/api/proveedores` y `/api/ranchos` requieren autorización y consultan vistas (`vwProveedor`, `vwRanchos`) con filtros de fecha o de proveedor.
5. **Creación de solicitud**: el endpoint valida en tiempo de ejecución si existe el stored procedure `sp_RFID_SolicitudCajones_Crear` consultando `INFORMATION_SCHEMA.ROUTINES`; según el resultado, ejecuta el SP o realiza un `INSERT` directo generando el folio con el patrón `SOL-{yyyyMMdd}-{número aleatorio 1000-9999}`. En ambos casos se registra un log inicial con estatus `S`.
6. **Consulta de solicitudes**: los endpoints de listado (`mis-solicitudes`, `solicitudes`, `solicitudes/{id}`) verifican primero si la tabla `Tb_RFID_Solicitud_Cajones` existe antes de consultar, y hacen `LEFT JOIN` con `vwProveedor` y `vwRanchos` para enriquecer los datos con nombres descriptivos.
7. **Actualización de campo**: el endpoint `PUT /api/solicitudes/{id}` primero recupera la solicitud, valida que el usuario autenticado sea el dueño (`UsuarioSolicita`), que el estatus sea `S`, y que el campo a modificar sea exactamente `Chofer` o `NoPlataforma`; luego construye dinámicamente el `UPDATE` usando el nombre de campo validado y ejecuta la actualización parametrizada solo en el valor.
8. **Cambio de estatus**: el endpoint `PUT /api/solicitudes/{id}/estatus` valida que el nuevo estatus pertenezca al conjunto `{S, A, E, C, R, P}`, que sea distinto al actual, actualiza el registro y registra el cambio en el log de auditoría.
9. **Log de auditoría (`LogHelper.cs`)**: función reutilizable que verifica si la tabla `Tb_RFID_Solicitud_Log` existe (vía `INFORMATION_SCHEMA.TABLES`) y la crea automáticamente si no está presente, antes de insertar el registro de auditoría. Los errores dentro de esta función se capturan y solo se escriben en consola, sin interrumpir el flujo principal.

## 📐 Reglas de Negocio

### 🔒 Restricciones
- Solo se puede editar una solicitud (`PUT /api/solicitudes/{id}`) si su estatus actual es `S` (Solicitada).
- Solo el usuario que creó la solicitud (`UsuarioSolicita`) puede editarla o consultar su log de auditoría.
- Al editar una solicitud, únicamente los campos `Chofer` y `NoPlataforma` son modificables.
- El login solo es válido para usuarios con `idEstatus = 1` y `PortalWeb = 1`.
- CORS solo permite los orígenes `http://gab.mrlucky.com.mx` y `http://189.206.160.206:82`.

### ✅ Validaciones
- En login: coincidencia exacta de usuario y password contra la tabla `Tb_RFID_Usuarios`.
- En actualización de campo: el nombre de campo (`dto.Campo`) debe ser exactamente `"Chofer"` o `"NoPlataforma"`; cualquier otro valor es rechazado.
- En cambio de estatus: el nuevo estatus debe ser un único carácter perteneciente al conjunto `{S, A, E, C, R, P}`.
- En cambio de estatus: no se permite establecer el mismo estatus que ya tiene la solicitud.
- Los valores de texto de catálogos (`prov_nombre`, `rch_nombre`) se limpian con `LTRIM`/`RTRIM` y, en el caso de ranchos, se eliminan además caracteres especiales (`CHAR(160)`, tab, retorno de carro).

### 🔁 Agrupaciones
- El catálogo de proveedores se obtiene como unión (`UNION`) de proveedores presentes en tres fuentes distintas de recepción: materia prima, producto terminado y espárrago, cada una filtrada a los últimos 365 días.
- Las consultas de listado de solicitudes agrupan datos de tres tablas/vistas mediante `LEFT JOIN`: la tabla de solicitudes, la vista de proveedores y la vista de ranchos.

### ⚙️ Reglas Operativas
- El folio de una solicitud se genera con el patrón `SOL-{yyyyMMdd}-{número aleatorio entre 1000 y 9999}` cuando no existe el stored procedure `sp_RFID_SolicitudCajones_Crear`.
- Toda creación de solicitud registra automáticamente una entrada de auditoría con estatus inicial `S`.
- Todo cambio de estatus registra automáticamente una entrada de auditoría con el estatus anterior y el nuevo.
- Si la tabla de auditoría `Tb_RFID_Solicitud_Log` no existe al momento de registrar un evento, se crea automáticamente con una estructura fija.
- Si la tabla `Tb_RFID_Solicitud_Cajones` no existe, los endpoints de consulta devuelven una lista vacía en lugar de generar un error.
- Existen dos endpoints funcionalmente redundantes para crear solicitudes (`/api/solicitudes/nueva` y `/api/solicitudes`), el segundo marcado como "legacy" para compatibilidad.

## 🔗 Dependencias

- **Framework**: ASP.NET Core 9.0 (Minimal API), `Microsoft.NET.Sdk.Web`.
- **Acceso a datos**: Dapper 2.1.35, `System.Data.SqlClient` 4.8.6 (acceso a SQL Server).
- **Autenticación**: `Microsoft.AspNetCore.Authentication.JwtBearer` 9.0.0, `System.IdentityModel.Tokens.Jwt`.
- **Documentación**: `Microsoft.AspNetCore.OpenApi` 9.0.11 y Swashbuckle.AspNetCore 6.5.0 (Swagger, solo en entorno de desarrollo).
- **Base de datos**: SQL Server, base de datos `GAB_Irapuato`, servidor `189.206.160.206:2352`.
- Tablas y vistas: `Tb_RFID_Usuarios`, `Tb_RFID_Solicitud_Cajones`, `Tb_RFID_Solicitud_Log`, `vwProveedor`, `vwRanchos`, `tb_mstr_recepcion_mp`, `tb_mstr_recepcion_pt`, `tb_mstr_recepcion_esparrago`.
- Stored procedure opcional: `sp_RFID_SolicitudCajones_Crear` (su existencia se verifica en tiempo de ejecución).
- **Frontend consumidor**: portal web en `http://gab.mrlucky.com.mx`.

## ⚠️ Riesgos Técnicos

- **Credenciales expuestas en repositorio público**: `appsettings.json` contiene en texto plano el usuario y password de SQL Server (`rfid_api_user` / `Gabira1`) y la clave simétrica JWT, comprometiendo la seguridad de la base de datos completa `GAB_Irapuato` y la posibilidad de forjar tokens válidos.
- **Clave JWT hardcodeada como fallback en código fuente**: `Program.cs` define una clave secreta de respaldo directamente en el código (`"x:C:J}GYZ3db%RNAf&!u<)O8!TBo3/9{S^R,g}dc/C-"`), visible en el repositorio, lo que permite falsificar tokens si la configuración externa no se aplica.
- **IP y puerto de base de datos de producción expuestos** en el repositorio público, ampliando la superficie de ataque.
- **SQL dinámico por concatenación de nombre de campo**: en `PUT /api/solicitudes/{id}`, el nombre de columna del `UPDATE` se interpola directamente en el string SQL (`$"UPDATE ... SET {dto.Campo} = @Valor ..."`). Aunque el valor de `dto.Campo` se valida contra una lista blanca antes de usarse, este patrón es frágil ante futuros cambios de código que amplíen los campos permitidos sin mantener la validación.
- **Uso de tipos `dynamic` para resultados de consultas** (por ejemplo en `login`, `solicitudes/{id}/estatus`), lo que elimina el chequeo de tipos en tiempo de compilación y puede provocar errores en tiempo de ejecución si cambia el esquema de la base de datos.
- **Comparaciones de estatus como cadenas de texto** (`"S"`, `"A"`, etc.) repetidas en múltiples endpoints sin una fuente única de verdad (enum o constante compartida), lo que facilita inconsistencias.
- **Verificación de existencia de tablas y stored procedures en cada petición** (`INFORMATION_SCHEMA`), lo que añade una consulta extra de overhead en cada request y sugiere que el esquema de base de datos aún está en proceso de definición/migración.
- **Manejo de errores que expone mensajes de excepción crudos al cliente** (`ex.Message` devuelto directamente en varias respuestas), lo que puede filtrar detalles internos del sistema o de la base de datos.
- **Ausencia de mecanismo de hash/salt visible para contraseñas**: el login compara `password` directamente en la consulta SQL, sin evidencia en el contexto disponible de que las contraseñas estén cifradas o hasheadas.
- **Redundancia funcional**: dos endpoints (`/api/solicitudes/nueva` y `/api/solicitudes`) duplican la lógica de creación de solicitud, aumentando el costo de mantenimiento y el riesgo de que diverjan con el tiempo.
- **Generación de folio no garantiza unicidad**: el patrón `SOL-{fecha}-{número aleatorio 1000-9999}` puede colisionar en el mismo día si se generan más de un pequeño número de solicitudes, ya que no se valida la unicidad contra la base de datos antes de insertar.
- **CORS con `AllowCredentials` combinado con orígenes fijos**: si en el futuro se amplía la lista de orígenes sin control estricto, existe riesgo de exposición de credenciales entre dominios.

## 🧪 Casos Edge

- Un usuario intenta editar una solicitud que no le pertenece: el endpoint responde `Unauthorized`.
- Un usuario intenta editar una solicitud que ya no está en estatus `S`: el endpoint responde `BadRequest` indicando que no se puede editar una solicitud procesada.
- Se solicita cambiar el estatus de una solicitud al mismo valor que ya tiene: se rechaza con `BadRequest`.
- La tabla `Tb_RFID_Solicitud_Cajones` no existe aún en la base de datos: los endpoints de listado devuelven una lista vacía en lugar de error.
- La tabla `Tb_RFID_Solicitud_Log` no existe al momento de registrar un evento: se crea automáticamente antes de insertar.
- El stored procedure `sp_RFID_SolicitudCajones_Crear` no existe: se usa una ruta alterna de inserción directa con generación de folio local.
- Falla el registro del log de auditoría (por cualquier excepción): el error se captura internamente y solo se imprime en consola, sin afectar la respuesta al cliente ni la operación principal (creación o cambio de estatus).
- Los campos `Chofer` y `NoPlataforma` llegan vacíos o nulos en la creación: se insertan como `null` en la base de datos.
- El campo `Valor` en la actualización llega vacío: se guarda como `null` en la base de datos (no como cadena vacía).
- Un usuario no autenticado intenta acceder a `/api/mis-solicitudes` u otros endpoints protegidos: recibe `Unauthorized`.

## 🧱 Suposiciones Detectadas

- Se asume que el campo `Estatus` de la tabla `Tb_RFID_Solicitud_Cajones` usa códigos de un solo carácter (`S`, `A`, `E`, `C`, `R`, `P`), sin que el contexto disponible defina explícitamente el significado de cada código salvo `S` (Solicitada).
- Se asume que `context.User.Identity?.Name` siempre refleja de forma confiable el usuario autenticado vía JWT, sin mecanismos adicionales de verificación de sesión.
- Se asume que la existencia de las tablas de negocio (`Tb_RFID_Solicitud_Cajones`, `Tb_RFID_Solicitud_Log`) puede variar entre entornos, ya que el código verifica su existencia en tiempo de ejecución antes de operar sobre ellas.
- Se asume que el stored procedure `sp_RFID_SolicitudCajones_Crear`, cuando existe, retorna al menos las columnas `IdSolicitud` y `FolioGenerado`, aunque su definición no está incluida en el contexto disponible.
- Se asume que los tres orígenes/entornos de despliegue son fijos (`http://gab.mrlucky.com.mx` y `http://189.206.160.206:82`), sin soporte visible para entornos adicionales (por ejemplo, staging) sin modificar el código.

## 📈 Recomendaciones Técnicas

1. **Rotar y externalizar credenciales inmediatamente**: mover la cadena de conexión SQL y la clave JWT a un almacén seguro (Azure Key Vault, variables de entorno protegidas, `dotnet user-secrets` en desarrollo), eliminar los valores hardcodeados de `Program.cs` y del historial de Git, y rotar la contraseña `rfid_api_user` y la clave JWT expuestas.
2. **Eliminar el fallback de clave JWT en código fuente**; si la configuración no está presente, la aplicación debería fallar al iniciar en lugar de usar una clave por defecto.
3. **Sustituir la interpolación de nombre de campo en el `UPDATE`** por un `switch`/diccionario explícito que mapee a sentencias SQL predefinidas y estáticas, eliminando cualquier construcción dinámica de SQL, incluso si hoy está validada.
4. **Centralizar los códigos de estatus** en un `enum` compartido (por ejemplo, `EstatusSolicitud`) en lugar de literales de cadena repetidos en cada endpoint, documentando el significado de cada valor (`S`, `A`, `E`, `C`, `R`, `P`).
5. **Evitar exponer `ex.Message` directamente al cliente**; registrar el detalle del error en un sistema de logging estructurado (por ejemplo, `ILogger`) y devolver mensajes genéricos al consumidor.
6. **Unificar los endpoints redundantes de creación de solicitud** (`/api/solicitudes/nueva` y `/api/solicitudes`) en uno solo, marcando el legacy como obsoleto (`[Obsolete]`) con un plan de retiro.
7. **Garantizar unicidad del folio** validando contra la base de datos o usando un mecanismo determinístico (por ejemplo, secuencia de base de datos) en lugar de un número aleatorio.
8. **Confirmar y documentar el mecanismo de almacenamiento de contraseñas** de `Tb_RFID_Usuarios`; si están en texto plano, migrar a un esquema de hash con sal (por ejemplo, bcrypt o PBKDF2).
9. **Retirar las verificaciones de `INFORMATION_SCHEMA` en cada petición** una vez que el esquema de base de datos esté estabilizado, ya que añaden latencia innecesaria en producción.
10. **Formalizar la definición del stored procedure `sp_RFID_SolicitudCajones_Crear`** como parte del control de versiones del proyecto (script de migración), para no depender de detección dinámica en tiempo de ejecución.

## 🧾 Resumen Ejecutivo

Este sistema es el motor detrás del portal web donde los usuarios de Mr. Lucky solicitan "cajones" (contenedores) que se rastrean mediante etiquetas RFID. Permite iniciar sesión, elegir proveedor y rancho, generar una solicitud con folio único, editar ciertos datos mientras la solicitud está pendiente, y dar seguimiento a cada solicitud junto con un historial de quién cambió qué y cuándo. Desde el punto de vista de negocio funciona correctamente y automatiza tareas antes manuales, pero tiene un riesgo de seguridad crítico e inmediato: las credenciales de acceso a la base de datos de producción y la llave de seguridad de las sesiones están escritas directamente en el código fuente, que está disponible públicamente en internet. Esto significa que, en su estado actual, cualquier persona con acceso al repositorio podría potencialmente entrar a la base de datos completa de la empresa o generar accesos falsos al portal. Se recomienda tratar este hallazgo como prioridad máxima antes de continuar con cualquier otra mejora.