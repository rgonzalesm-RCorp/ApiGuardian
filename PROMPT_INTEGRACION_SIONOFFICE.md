# Tarea: integrar "Cuenta de cobro" en la página de Perfil de Sion Office

Primero revisa la estructura del proyecto (framework, cómo se hacen las llamadas HTTP, cómo se obtiene el usuario logueado, componentes de modal/select/toast existentes) y reutiliza esos patrones. No agregues librerías nuevas si el proyecto ya tiene equivalentes.

## Objetivo

En la página de **Perfil** del usuario, agregar una sección "Cuenta de cobro" con un botón **"Agregar cuenta"**. El botón abre un **modal** con un formulario para registrar la cuenta bancaria del usuario. Los datos se guardan en la API Guardian.

## API (ApiGuardian)

- URL base: configurable por variable de entorno (ej. `GUARDIAN_API_URL`), en desarrollo `http://localhost:5237`. No la dejes fija en el código.
- Todas las respuestas son **HTTP 200** con este formato:
  `{ "status": boolean, "mensaje": string, "data": ... }`
  **Siempre revisa `status`**: `status=false` es un error funcional; muestra `mensaje` al usuario.
- No requiere autenticación. Enviar el header `usuario` con el identificador del usuario logueado (sirve para registrar quién hizo el cambio).
- `usuarioIdSO` / `lUsuarioIdSO` = **id del usuario logueado en Sion Office (texto)**. Sale de la sesión; nunca lo escribe el usuario.

### Endpoints

1. `GET /api/SionOffice/catalogos` → combos del formulario

   ```json
   {
     "status": true,
     "mensaje": "...",
     "data": {
       "listaTipoCuenta": [
         { "lTipoCuentaId": 0, "sNombre": "No Tiene Cuenta" },
         { "lTipoCuentaId": 1, "sNombre": "Cuenta de Banco SUS" },
         { "lTipoCuentaId": 2, "sNombre": "Cuenta de Banco BS" },
         { "lTipoCuentaId": 3, "sNombre": "Sion Pay" },
         { "lTipoCuentaId": 4, "sNombre": "Pagos a Terceros" }
       ],
       "listaBanco": [
         { "lBancoId": 5, "sNombre": "BANCO X", "sCodigo": "BX" }
       ]
     }
   }
   ```

2. `GET /api/SionOffice/cuenta` · header `usuarioIdSO: <id>` → cuenta activa del usuario (`status=false` si no tiene una)

   ```json
   {
     "lCuentaId": 10, "lUsuarioIdSO": "abc",
     "lBancoId": 5, "banco": "BANCO X", "moneda": "SUS",
     "lTipoCuentaId": 1, "tipoCuenta": "Cuenta de Banco SUS",
     "sNroCuenta": "0012345678", "sNombre": "JUAN PEREZ", "sCarnet": "1234567 SC",
     "estado": 1, "fechaAdd": "...", "fechaMod": "..."
   }
   ```

3. `POST /api/SionOffice/cuenta/insert` · header `usuario` · body:

   ```json
   {
     "lUsuarioIdSO": "abc",
     "lBancoId": 5,
     "lTipoCuentaId": 1,
     "sNroCuenta": "0012345678",
     "sNombre": "JUAN PEREZ",
     "sCarnet": "1234567 SC",
     "estado": 1
   }
   ```

   → `data: { "lCuentaId": 10 }`

4. `PUT /api/SionOffice/cuenta/update` · header `usuario` · el mismo body + `"lCuentaId": 10` (no se puede cambiar `lUsuarioIdSO`).

5. `DELETE /api/SionOffice/cuenta/delete` · headers `lCuentaId`, `usuario` → desactiva la cuenta.

## Comportamiento en Perfil

- Al cargar Perfil, llamar `GET /cuenta`:
  - **Sin cuenta** (`status=false`): mostrar el texto "No tienes una cuenta de cobro registrada" y el botón **"Agregar cuenta"**.
  - **Con cuenta**: mostrar una tarjeta con tipo de cuenta, banco (y moneda), nro. de cuenta enmascarado (solo los últimos 4 dígitos, ej. `******5678`), nombre y carnet, con los botones **"Editar"** (abre el mismo modal precargado y usa PUT) y **"Eliminar"** (pide confirmación y usa DELETE). **No mostrar "Agregar cuenta"**: el usuario solo puede tener **una cuenta activa**.
- Después de guardar o eliminar: cerrar el modal, mostrar un toast con `mensaje` y volver a cargar la cuenta.

## Modal "Agregar cuenta" / "Editar cuenta"

Campos (cargar los combos con `GET /catalogos` al abrir el modal, una sola vez por sesión de página):

| Campo | Control | Body | Reglas |
|---|---|---|---|
| Tipo de cuenta | select con `listaTipoCuenta` | `lTipoCuentaId` | obligatorio |
| Banco | select con `listaBanco` (muestra `sNombre`) | `lBancoId` | obligatorio |
| Nro. de cuenta | texto (no numérico: conserva ceros a la izquierda) | `sNroCuenta` | obligatorio, máx. 50 |
| Nombre del titular | texto, en mayúsculas | `sNombre` | obligatorio, máx. 150 |
| Carnet de identidad | texto, en mayúsculas (admite extensión, ej. `1234567 SC`) | `sCarnet` | obligatorio, máx. 30 |

- `estado` no se muestra: enviar siempre `1`.
- `lUsuarioIdSO` no se muestra: tomarlo de la sesión.
- **Regla de Sion Pay:** si el tipo de cuenta es **0 (No Tiene Cuenta)** o **3 (Sion Pay)**, seleccionar automáticamente el banco cuyo `sNombre` coincida con `/sion\s*pay/i` y **deshabilitar** el select de banco. Si ese banco no está en la lista, mostrar una advertencia y no permitir guardar. Con otro tipo, habilitar el select de banco.
- Recortar espacios al inicio y al final antes de enviar. Validar en el cliente antes de llamar a la API, pero mostrar siempre el `mensaje` del backend si responde `status=false` (por ejemplo "El usuario ya tiene una cuenta activa…", "Para el tipo de cuenta seleccionado el banco debe ser SION PAY.").
- Botón "Guardar" deshabilitado mientras el formulario no sea válido y mientras se está enviando (evita envíos dobles). Botón "Cancelar" cierra el modal sin guardar.
- Manejar errores de red (API caída) con un toast genérico, sin romper la página de Perfil.

## Entregables

- Servicio/cliente de la API SionOffice (catálogos, obtener, crear, actualizar, eliminar), siguiendo el patrón de servicios del proyecto.
- Sección en Perfil + modal reutilizable para crear y editar.
- Variable de entorno de la URL base documentada en el `.env.example` (o el archivo equivalente).
- Resumen final: archivos creados o modificados y cómo probarlo localmente. No hagas commit.
