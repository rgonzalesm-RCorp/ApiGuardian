# Análisis: guardado de cuenta en SionOffice

Fecha: 2026-12-01 · Estado: **implementado** (pendiente ejecutar `src/query/sionoffice_cuenta.sql` y probar en base de desarrollo)

## 1. Objetivo

Agregar al controller `SionOfficeController` (ya existente, `GET /api/SionOffice/catalogos`) las operaciones para registrar la cuenta de cobro de un usuario de Sion Office:

| Campo pedido | Significado |
|---|---|
| `BancoId` | Banco del catálogo `administracionbanco` (`listaBanco` de `/catalogos`) |
| `TipoCuentaId` | Tipo de cuenta 0–4 (`listaTipoCuenta` de `/catalogos`) |
| `UsuarioIdSO` | Identificador del usuario en Sion Office |
| `NroCuenta` | Número de cuenta bancaria |
| `Nombre` | Nombre del titular |
| `Carnet` | Carnet de identidad del titular |
| `Estado` | 1 = activa, 0 = inactiva/eliminada |

Operaciones: crear, actualizar, eliminar y obtener.

## 2. Situación actual

- **No existe una tabla para esto.** Hoy la cuenta bancaria de un asesor vive como columnas dentro de `administracioncontacto` (`ctienecuenta`, `lcuentabanco`, `lbanco_id`, `snombrecompleto`, `scedulaidentidad`…), gestionadas por `AdministracionCuentaBancoRepository`. Esa tabla está ligada a `lcontacto_id`, no a un usuario de Sion Office, así que **no se debe reutilizar**: mezclaría dos orígenes y el proceso de comisiones/aplicaciones lee esas columnas.
- `TipoCuentaId` reutiliza los valores de `cTieneCuenta` (0 No tiene cuenta, 1 SUS, 2 BS, 3 Sion Pay, 4 Pagos a terceros), hoy fijos en `SionOfficeService`.
- Convención observada en `administracionbanco`: PK `AUTO_INCREMENT`, `estado TINYINT`, columnas de auditoría `fechaadd/usuarioadd/fechamod/usuariomod`, y **eliminación lógica** (`estado = 0`).
- La base MySQL es **5.5.28** (ver auditoría MigracionDB): el DDL debe ser compatible. En particular, `DATETIME` no admite `DEFAULT CURRENT_TIMESTAMP` en 5.5, así que las fechas se llenan con `NOW()` desde el query, como ya se hace en el resto del proyecto.

## 3. Modelo de datos propuesto

Tabla nueva `sionofficecuenta` (script en `src/query/sionoffice_cuenta.sql`, a ejecutar manualmente como los demás):

```sql
CREATE TABLE sionofficecuenta (
    lcuenta_id      INT AUTO_INCREMENT PRIMARY KEY,
    lusuarioidso    VARCHAR(100) NOT NULL,
    lbanco_id       INT          NOT NULL,
    ltipocuenta_id  TINYINT      NOT NULL,
    snrocuenta      VARCHAR(50)  NOT NULL,          -- texto: conserva ceros a la izquierda y guiones
    snombre         VARCHAR(150) NOT NULL,
    scarnet         VARCHAR(30)  NOT NULL,          -- texto: admite complemento/extensión (ej. 1234567-1B SC)
    estado          TINYINT      NOT NULL DEFAULT 1,
    fechaadd        DATETIME,
    usuarioadd      VARCHAR(50),
    fechamod        DATETIME,
    usuariomod      VARCHAR(50),
    KEY idx_sionofficecuenta_usuario (lusuarioidso, estado),
    KEY idx_sionofficecuenta_banco (lbanco_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;
```

Decisiones:

- **`NroCuenta` y `Carnet` como texto**, no numéricos. `administracioncontacto.lcuentabanco` es numérico y pierde ceros a la izquierda; no repetir eso.
- **PK `AUTO_INCREMENT`** + `SELECT LAST_INSERT_ID()` para devolver el id creado (igual que `administracionbanco`; evita el patrón `MAX(id)+1` con su riesgo de colisión).
- **Sin FOREIGN KEY física** a `administracionbanco`, siguiendo el resto del esquema; la integridad se valida en la API (sección 5). Se puede agregar si se prefiere.
- **Unicidad**: no se crea `UNIQUE` en BD porque la eliminación es lógica (un registro con `estado=0` bloquearía uno nuevo). La regla "una cuenta activa por usuario" se valida en la API (ver P2).

## 4. Endpoints propuestos

Ruta base `/api/SionOffice`, sobre `{ status, mensaje, data }` y HTTP 200 como el resto de la API. Nombres de subruta siguiendo el estilo `insert/update/delete` de `AdministracionBanco`.

| Método | Ruta | Entrada | Respuesta `data` |
|---|---|---|---|
| GET | `/cuenta` | header `usuarioIdSO` | la cuenta activa del usuario |
| GET | `/cuenta/id` | header `lCuentaId` | una cuenta (incluye inactiva) |
| POST | `/cuenta/insert` | body JSON + header `usuario` | `{ lCuentaId }` creado |
| PUT | `/cuenta/update` | body JSON (con `lCuentaId`) + header `usuario` | `""` |
| DELETE | `/cuenta/delete` | headers `lCuentaId`, `usuario` | `""` |

Body de insert/update (camelCase, como el resto):

```json
{
  "lCuentaId": 0,
  "lBancoId": 5,
  "lTipoCuentaId": 1,
  "lUsuarioIdSO": 1234,
  "sNroCuenta": "0012345678",
  "sNombre": "JUAN PEREZ",
  "sCarnet": "1234567 SC",
  "estado": 1
}
```

Respuesta del GET (incluye nombres para que el front no tenga que cruzar catálogos):

```json
{
  "lCuentaId": 10, "lUsuarioIdSO": 1234,
  "lBancoId": 5, "banco": "BANCO X", "moneda": "SUS",
  "lTipoCuentaId": 1, "tipoCuenta": "Cuenta de Banco SUS",
  "sNroCuenta": "0012345678", "sNombre": "JUAN PEREZ", "sCarnet": "1234567 SC",
  "estado": 1, "fechaAdd": "...", "usuarioAdd": "...", "fechaMod": "...", "usuarioMod": "..."
}
```

`tipoCuenta` se resuelve en el servicio con la lista fija ya existente; `banco`/`moneda` vienen del `LEFT JOIN`.

## 5. Queries

**GET por usuario**
```sql
SELECT c.lcuenta_id AS LCuentaId, c.lusuarioidso AS LUsuarioIdSO,
       c.lbanco_id AS LBancoId, IFNULL(ab.snombre,'') AS Banco, IFNULL(am.snombre,'') AS Moneda,
       c.ltipocuenta_id AS LTipoCuentaId, c.snrocuenta AS SNroCuenta,
       c.snombre AS SNombre, c.scarnet AS SCarnet, c.estado AS Estado,
       c.fechaadd AS FechaAdd, c.usuarioadd AS UsuarioAdd, c.fechamod AS FechaMod, c.usuariomod AS UsuarioMod
FROM sionofficecuenta c
LEFT JOIN administracionbanco  ab ON ab.lbanco_id  = c.lbanco_id
LEFT JOIN administracionmoneda am ON am.lmoneda_id = ab.lmoneda_id
WHERE c.lusuarioidso = @LUsuarioIdSO AND c.estado = 1;
```
GET por id: mismo SELECT con `WHERE c.lcuenta_id = @LCuentaId`.

**INSERT**
```sql
INSERT INTO sionofficecuenta
  (lusuarioidso, lbanco_id, ltipocuenta_id, snrocuenta, snombre, scarnet, estado,
   fechaadd, usuarioadd, fechamod, usuariomod)
VALUES
  (@LUsuarioIdSO, @LBancoId, @LTipoCuentaId, @SNroCuenta, @SNombre, @SCarnet, @Estado,
   NOW(), @Usuario, NOW(), @Usuario);
SELECT LAST_INSERT_ID();
```

**UPDATE**
```sql
UPDATE sionofficecuenta
SET lbanco_id = @LBancoId, ltipocuenta_id = @LTipoCuentaId, snrocuenta = @SNroCuenta,
    snombre = @SNombre, scarnet = @SCarnet, estado = @Estado,
    fechamod = NOW(), usuariomod = @Usuario
WHERE lcuenta_id = @LCuentaId;
```
`lusuarioidso` **no** se actualiza: una cuenta no cambia de dueño; si cambia, se elimina y se crea otra.

**DELETE (lógico)**
```sql
UPDATE sionofficecuenta
SET estado = 0, fechamod = NOW(), usuariomod = @Usuario
WHERE lcuenta_id = @LCuentaId AND estado = 1;
```

**Validaciones auxiliares**
```sql
-- banco existe y está activo
SELECT COUNT(*) FROM administracionbanco WHERE lbanco_id = @LBancoId AND estado = 1;
-- ya existe cuenta activa del usuario (insert: sin excluir; update: excluyendo la propia)
SELECT COUNT(*) FROM sionofficecuenta
WHERE lusuarioidso = @LUsuarioIdSO AND estado = 1 AND lcuenta_id <> @LCuentaId;
```

## 6. Reglas de validación (en el servicio)

1. `lUsuarioIdSO` > 0 (o no vacío si es texto).
2. `lTipoCuentaId` dentro de la lista fija (0–4; el 0 se permite, ver P3).
3. `lBancoId` existe y está activo en `administracionbanco`.
4. Si `lTipoCuentaId` es 3 (Sion Pay) **o 0 (No Tiene Cuenta, se paga por Sion Pay)**, el banco debe ser el de nombre "SION PAY" (regla del front en `IngresoCuenta.js` ampliada al tipo 0). Se valida en el backend para no depender del front.
5. `sNroCuenta`, `sNombre`, `sCarnet` obligatorios, con `Trim()`; `sNombre` en mayúsculas (el front ya lo muestra así). Longitudes ≤ columnas.
6. `estado` ∈ {0, 1}.
7. Una sola cuenta activa por usuario. Se valida en el repositorio dentro de un bloqueo MySQL por usuario (`GET_LOCK`/`RELEASE_LOCK`, nombre con hash SHA1 del usuario) para que dos altas simultáneas no creen dos cuentas activas.
8. Update/Delete sobre un `lCuentaId` inexistente → `status=false`, "No se encontró el registro".

## 7. Archivos a tocar (cuando se implemente)

| Capa | Archivo | Cambio |
|---|---|---|
| SQL | `src/query/sionoffice_cuenta.sql` | nuevo: DDL de la tabla |
| Domain | `Domain/DTO/SionOfficeDto.cs` | agregar `SionOfficeCuentaDto` (body) y `SionOfficeCuentaListaDto` (GET) |
| Application | `Application/Interface/ISionOfficeRepository.cs` | métodos `GetCuentasPorUsuario`, `GetCuentaPorId`, `InsertCuenta`, `UpdateCuenta`, `DeleteCuenta`, `ExisteBancoActivo`, `ExisteCuentaActiva` |
| Application | `Application/Interfaces/ISionOfficeService.cs` | `ObtenerCuentasAsync`, `ObtenerCuentaAsync`, `InsertarCuentaAsync`, `ActualizarCuentaAsync`, `EliminarCuentaAsync` |
| Infrastructure | `Infrastructure/Repositories/SionOfficeRepository.cs` | queries de la sección 5, con el mismo logging Info/Error |
| Api | `Api/Services/SionOfficeService.cs` | validaciones de la sección 6 |
| Api | `Api/Controllers/SionOfficeController.cs` | 5 acciones de la sección 4 |
| Doc | `AGENTS.md` | ampliar la fila `/api/SionOffice` |

Program.cs no cambia: el servicio y el repositorio ya están registrados.

## 8. Riesgos y consideraciones

- **Sin autenticación**: la API no valida identidad. Cualquiera que llegue al endpoint podría modificar la cuenta de otro `UsuarioIdSO`. Si Sion Office llama directo (no a través de FrontGuardian), conviene al menos una API key por header o restringir por red. Fuera de alcance de este cambio, pero hay que decidirlo antes de exponerlo.
- **Datos personales** (carnet, nro. de cuenta): el patrón actual de logging serializa el objeto completo a `Logs/*.log`. Propuesta: en estos métodos loguear solo ids y enmascarar `sNroCuenta`/`sCarnet` (ej. últimos 4 dígitos).
- **Tipos de cuenta fijos en código**: si cambian, hay que tocar el front (`IngresoCuenta.js`) y `SionOfficeService`. Una tabla catálogo lo resolvería, pero no es necesario ahora.
- **Pruebas**: no hay proyecto de tests; verificación por compilación + pruebas manuales en una base de desarrollo, nunca producción.

## 9. Preguntas abiertas

| # | Pregunta | Supuesto si no hay respuesta |
|---|---|---|
| P1 | ¿`UsuarioIdSO` es numérico o texto (GUID, usuario, correo)? | **Respondido: texto** → `VARCHAR(100)` |
| P2 | ¿Un usuario puede tener **una** cuenta activa o **varias** (ej. una SUS y una BS)? | **Respondido: una sola activa** |
| P3 | ¿Se permite guardar `TipoCuentaId = 0` "No Tiene Cuenta"? | **Respondido: sí, y exige banco SION PAY** (además de nro. cuenta, nombre y carnet) |
| P4 | ¿Esta cuenta debe relacionarse con `administracioncontacto` (asesor Guardian) o es independiente? | Independiente |
| P5 | ¿Quién consume estos endpoints: FrontGuardian o Sion Office directamente? (afecta header `usuario` y seguridad) | **Respondido: Sion Office directo.** Header `usuario` opcional; si no viene, la auditoría usa el `lUsuarioIdSO` |
| P6 | ¿Se necesita un GET paginado/listado general (todas las cuentas, búsqueda por nombre/carnet)? | No por ahora |
| P7 | ¿Validar formato del carnet o del nro. de cuenta por banco? | Solo obligatorio y longitud |

## 10. Fases

| Fase | Contenido | Estado |
|---|---|---|
| 0 | Análisis y respuestas P1–P5 | ✅ |
| 1 | `GET /catalogos` | ✅ |
| 2 | Tabla `sionofficecuenta` (`src/query/sionoffice_cuenta.sql`) | ⏳ script listo; lo ejecuta el usuario en la base de desarrollo |
| 3 | CRUD de cuenta (controller, servicio, repositorio, DTOs) | ✅ compila |
| 4 | Pruebas manuales con `src/Api/SionOffice.http` (12 casos) | ⏳ depende de la fase 2 |
| 5 | Seguridad (API key) | ❌ decidido no hacerlo por ahora; se protege por red |
| 6 | Tipo 0 exige SION PAY; bloqueo contra altas simultáneas | ✅ |
| 7 | Rama + commit, DDL en producción, publicar API, documentación para Sion Office | ⏳ |
