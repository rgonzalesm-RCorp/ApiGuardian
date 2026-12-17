# Plan: sincronización automática de cuentas Sion Office → Guardian

Fecha: 2026-12-17 · Estado: **fases 1–4 implementadas** (compila; DDL sin ejecutar, sin probar contra base). Fases 5–6 pendientes.

## 1. Objetivo

Automatizar lo que hoy hace a mano `src/query/actualizar_cuentas_contacto_desde_sionoffice.sql`:

- Correr **cada 3 horas** la actualización de la cuenta de cobro de `administracioncontacto` con las cuentas activas de `sionofficecuenta`.
- **Guardar un registro** de cada corrida y de cada contacto modificado, con el valor anterior y el nuevo, para auditar y poder revertir.

## 2. Reglas (las mismas del script manual)

| Regla | Detalle |
|---|---|
| Cruce | `sionofficecuenta.lusuarioidso = administracioncontacto.scedulaidentidad` (CI, uno a uno) |
| Origen | solo `sionofficecuenta.estado = 1` |
| Destino | solo `cbaja = '0'` y `lcontacto_id > 0` |
| Campos | `ctienecuenta ← ltipocuenta_id`, `lbanco_id ← lbanco_id`, `lcuentabanco ← snrocuenta`, `susuariomod`, `dtfechamod = NOW()` |
| No se tocan | nombre, CI, `lcodigobanco`, `sotro`, `cbaja`, **`dtfecharegistro`** |
| Idempotencia | solo filas con algún dato distinto; una corrida sin cambios no escribe en `administracioncontacto` |

## 3. Dónde vive el proceso

**Job de Quartz dentro de ApiGuardian**, igual que `SimulacionJob` (Quartz ya está activo en `Program.cs`).

Descartado:
- *MySQL EVENT*: 5.5 lo permite, pero depende de `event_scheduler=ON` en el servidor, no deja log de aplicación y la lógica queda fuera del repositorio.
- *cron del sistema operativo con el .sql*: no guarda detalle fácilmente y queda fuera del despliegue de la API.

## 4. Registro de actualizaciones (DDL nuevo, MySQL 5.5)

Script nuevo `src/query/sionoffice_sync_cuenta_log.sql` (ejecutar a mano, como los demás).

```sql
-- Una fila por corrida
CREATE TABLE sionofficesynccuenta (
    lsync_id         INT AUTO_INCREMENT PRIMARY KEY,
    dtinicio         DATETIME     NOT NULL,
    dtfin            DATETIME,
    sorigen          VARCHAR(20)  NOT NULL,   -- 'cron' | 'manual'
    susuario         VARCHAR(100) NOT NULL,
    sestado          VARCHAR(20)  NOT NULL,   -- 'EN_CURSO' | 'OK' | 'ERROR'
    lcuentas_leidas  INT DEFAULT 0,           -- cuentas activas en Sion Office
    lactualizados    INT DEFAULT 0,
    lya_coinciden    INT DEFAULT 0,
    lsin_contacto    INT DEFAULT 0,
    lcontacto_baja   INT DEFAULT 0,
    smensaje         VARCHAR(1000),           -- error o resumen
    KEY idx_sionofficesynccuenta_inicio (dtinicio)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;

-- Una fila por contacto modificado (antes / después)
CREATE TABLE sionofficesynccuentadetalle (
    ldetalle_id        INT AUTO_INCREMENT PRIMARY KEY,
    lsync_id           INT          NOT NULL,
    lcuenta_id         INT          NOT NULL,  -- sionofficecuenta
    lcontacto_id       INT          NOT NULL,
    sci                VARCHAR(100) NOT NULL,
    ctienecuenta_ant   VARCHAR(5),
    lbanco_id_ant      INT,
    lcuentabanco_ant   VARCHAR(50),
    ctienecuenta_nue   VARCHAR(5),
    lbanco_id_nue      INT,
    lcuentabanco_nue   VARCHAR(50),
    dtfecha            DATETIME     NOT NULL,
    KEY idx_syncdetalle_sync (lsync_id),
    KEY idx_syncdetalle_contacto (lcontacto_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;
```

Decisiones:
- Se registra **cada corrida**, aunque no cambie nada (para saber que el job está vivo).
- El detalle guarda **solo los contactos modificados**; los "sin contacto" y "dado de baja" van como contadores en la cabecera. (Opcional, ver P3: guardar también esas incidencias en el detalle.)
- Con el detalle se puede revertir una corrida concreta: `UPDATE ... SET campo = campo_ant WHERE lsync_id = X`.

## 5. Flujo de una corrida

1. Insertar cabecera `sionofficesynccuenta` con `EN_CURSO` (fuera de la transacción, para que quede aunque falle).
2. `START TRANSACTION`.
3. `SELECT ... FOR UPDATE` de los contactos a actualizar (mismo `JOIN` + `NOT (coincide)` del script) → lista con valores anteriores y nuevos.
4. `INSERT` del detalle con esa lista (`INSERT ... SELECT` en una sola sentencia, antes del `UPDATE`).
5. `UPDATE` igual al del script, `susuariomod = 'SionOfficeSync'`.
6. Validar que `ROW_COUNT()` del `UPDATE` = filas del detalle; si no, `ROLLBACK`.
7. `COMMIT`.
8. Calcular contadores (leídas, coinciden, sin contacto, baja) y cerrar la cabecera con `OK` y `dtfin`.
9. Si hay excepción: `ROLLBACK` y cerrar la cabecera con `ERROR` + mensaje; `LogError`. El job no relanza la excepción (Quartz reintentaría solo en el siguiente disparo).

## 6. Piezas de código (siguiendo la arquitectura actual)

| Capa | Archivo nuevo / cambio |
|---|---|
| Domain | `Entities/SionOfficeSyncCuenta.cs` (cabecera, detalle, resultado) |
| Application | `Interface/ISionOfficeSyncCuentaRepository.cs` |
| Infrastructure | `Repositories/SionOfficeSyncCuentaRepository.cs` (Dapper + `DapperContext`, transacción, SQL del punto 5) |
| Api | `Jobs/SionOffice/SionOfficeSyncCuentaJob.cs` con `[DisallowConcurrentExecution]` |
| Api | `Program.cs`: registrar repositorio, job y trigger dentro del `AddQuartz` existente (no crear un segundo `AddQuartz`/`AddQuartzHostedService`) |
| Api | `SionOfficeController`: endpoints (ver 7) |
| Config | `appsettings.json` **y** `appsettings.json.example`: sección nueva |
| Docs | actualizar `PLAN_SIONOFFICE_CUENTA.md`/`AGENTS.md` y dejar el `.sql` manual como respaldo |

Configuración propuesta:

```json
"SionOfficeSyncCuenta": {
  "Habilitado": true,
  "Cron": "0 0 0/3 * * ?",
  "ZonaHoraria": "America/La_Paz",
  "Usuario": "SionOfficeSync",
  "HabilitarEndpointManual": false
}
```

Trigger: `0 0 0/3 * * ?` en hora Bolivia → 00:00, 03:00, 06:00 … 21:00. Si `Habilitado = false` no se registra el trigger.

## 7. Endpoints (opcionales)

| Método | Ruta | Uso |
|---|---|---|
| POST | `/api/SionOffice/sync-cuentas/ejecutar` | corrida manual (`sorigen = 'manual'`), solo si `HabilitarEndpointManual` |
| GET | `/api/SionOffice/sync-cuentas` | últimas corridas (cabecera), con filtro de fechas |
| GET | `/api/SionOffice/sync-cuentas/{id}` | detalle de una corrida |

Formato de respuesta `{ status, mensaje, data }` como el resto de la API.

## 8. Fases

| Fase | Contenido | Salida |
|---|---|---|
| 0 | Confirmar preguntas abiertas (sección 10) | decisiones |
| 1 | DDL de las 2 tablas de log; ejecutar en desarrollo | script `.sql` |
| 2 | Entidades + interfaz + repositorio con el flujo del punto 5 | compila |
| 3 | Job Quartz + config + registro en `Program.cs` | job dispara en desarrollo (probar con cron corto, p. ej. cada 2 min, y volver a 3 h) |
| 4 | Endpoints de consulta / manual | `.http` en `SionOffice.http` |
| 5 | Pruebas en desarrollo | ver 9 |
| 6 | Despliegue: DDL en producción, publicar API, vigilar las 2–3 primeras corridas | registro con `OK` |

## 9. Pruebas

- Corrida sin diferencias → cabecera `OK`, `lactualizados = 0`, sin detalle, sin cambios en `administracioncontacto`.
- Cuenta nueva/modificada en Sion Office → 1 detalle con antes/después correctos; `susuariomod`/`dtfechamod` actualizados; `dtfecharegistro` sin cambio.
- CI sin contacto y contacto dado de baja → solo contadores.
- Segunda corrida seguida → 0 actualizados (idempotente).
- Error forzado (p. ej. tabla renombrada) → `ROLLBACK`, cabecera `ERROR` con mensaje.
- Dos disparos solapados → `DisallowConcurrentExecution` impide la segunda.
- Revertir una corrida con el detalle.

## 10. Decisiones del usuario (2026-12-17)

| # | Decisión |
|---|---|
| P1 | Varias instancias: lo más seguro → `GET_LOCK('guardian_sionoffice_sync_cuenta', 0)` en MySQL + `[DisallowConcurrentExecution]`. Si otra corrida tiene el bloqueo, la nueva se omite sin registrar cabecera (solo log). |
| P2 | `lcuentabanco`: se mantiene la comparación tal como está en el script manual. |
| P3 | Solo contadores para "sin contacto" y "dado de baja" (propuesta por defecto). |
| P4 | Cuentas desactivadas en Sion Office: no se hace nada en Guardian. |
| P5 | Sion Office manda siempre: sobrescribe cambios manuales de Ingreso Cuenta. |
| P6 | Sin purga del log por ahora. |
| P7 | El script manual ya se ejecutó una vez; la primera corrida automática solo aplicará diferencias nuevas. |

Detalles de implementación:
- `ctienecuenta` se compara con `IFNULL(..., '')` para que un valor NULL no quede excluido para siempre (en el script manual `NOT(NULL ...)` lo dejaba fuera).
- Trigger con `WithMisfireHandlingInstructionDoNothing`: si la API estaba apagada, no recupera corridas perdidas; espera la siguiente.
- Si la cantidad de contactos actualizados difiere de la del detalle (p. ej. CI duplicado activo en Sion Office), se hace `ROLLBACK` y la corrida queda en `ERROR`.

## 11. Historial de la cuenta del contacto (pedido 2026-12-17)

El detalle por corrida (`sionofficesynccuentadetalle`) se reemplazó por **un historial único** `historialcuentacontacto`
(en `src/query/sionoffice_sync_cuenta_log.sql`), que registran los dos lugares que cambian la cuenta:

| Origen (`sorigen`) | Quién escribe | `susuario` |
|---|---|---|
| `INGRESO_CUENTA` | `PUT api/AdministracionCuentaBanco/update` (pantalla Ingreso Cuenta) | `usuario` del body (`user.usuarioDominio` del frontend) |
| `SIONOFFICE` | job de sincronización (con `lsync_id` y `lcuentaso_id`) | usuario de Sion Office que registró/modificó la cuenta (`sionofficecuenta.usuariomod`, si no `usuarioadd`, si no `SionOfficeSync`) |

- Cada fila guarda **valor anterior (`_ant`) y nuevo (`_nue`)** de: tipo de cuenta, banco, nro. de cuenta, código banco, nombre, CI, NIT, baja y comentario (`sotro`), más `dtfecha`.
- Solo se registra si algún dato cambió (guardar sin cambios no genera fila).
- En Ingreso Cuenta, lectura anterior (`FOR UPDATE`), `UPDATE` e historial van en **una transacción**: si el historial no se puede guardar, la actualización tampoco se guarda. Los valores nuevos se leen de la base después del `UPDATE` (ya convertidos a los tipos de las columnas).
- Consulta: `GET api/AdministracionCuentaBanco/historial` (header `lContactoId`) y `GET api/SionOffice/sync-cuentas/{id}` (cambios de una corrida).
- **Orden de despliegue obligatorio**: ejecutar el DDL antes de publicar la API; sin la tabla, Ingreso Cuenta deja de guardar.

## 12. Preguntas abiertas / riesgos (originales)

- **P1. Varias instancias de la API**: si se despliega más de una, el job correría en cada una (Quartz en memoria). Mitigación: tomar un `GET_LOCK('sionoffice_sync', 0)` en MySQL al inicio, o habilitar el job solo en una instancia con `Habilitado`.
- **P2. Tipo de `lcuentabanco`**: `PLAN_SIONOFFICE_CUENTA.md` indica que es numérico y pierde ceros a la izquierda. Si es así, una cuenta como `0012345` nunca "coincidiría" con `snrocuenta` y se reescribiría cada 3 horas, llenando el log. Hay que verificar el tipo y, si es numérico, comparar normalizando (o decidir cambiar la columna).
- **P3. ¿Registrar también "sin contacto" y "dado de baja" en el detalle?** Útil para que soporte los corrija; propuesta por defecto: solo contadores.
- **P4. Cuentas desactivadas en Sion Office (`estado = 0`)**: hoy no se hace nada (la cuenta en Guardian queda como está). ¿Se mantiene así o se debe limpiar la cuenta en Guardian?
- **P5. Prioridad frente a Ingreso Cuenta**: si alguien edita la cuenta en Guardian a mano, la siguiente corrida la sobrescribe con la de Sion Office. ¿Sion Office manda siempre?
- **P6. Retención del log**: crecerá 8 cabeceras/día; propuesta: no purgar por ahora (es poco volumen).
- **P7. Primera corrida**: el script manual del 2026-12-08 quizá nunca se ejecutó; la primera corrida automática aplicará todas las diferencias acumuladas. Revisar antes el SELECT "ANTES" del script.
