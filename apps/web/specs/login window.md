# Integración de autenticación en la web

## Objetivo

Permitir que una persona cree una cuenta, inicie sesión con correo y contraseña y cierre su sesión desde la tienda, utilizando los endpoints de autenticación de NovaKart. La interfaz debe reflejar el estado real de la sesión y conservar el idioma de navegación.

## Contexto

La API expone `/api/v1/auth/signup`, `/signin` y `/me`. La web ya dispone de Auth.js v5 con estrategia JWT, su ruta de handlers y `SessionProvider`, pero no tiene proveedores configurados. El encabezado muestra un avatar fijo y el `fetcher` de servidor aún no adjunta el token. La configuración incluye `API_URL`, `API_MODE` y `AUTH_SECRET`.

## Contrato de la API

Las rutas siguientes son relativas a `API_URL`; los cuerpos son JSON y las propiedades usan camelCase.

| Operación                  | Solicitud                                                                                    | Respuesta relevante                                                                                  |
| -------------------------- | -------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| `POST /api/v1/auth/signup` | `{ "username": "...", "email": "...", "password": "...", "phone": null }`; teléfono opcional | `201`: perfil `{ id, username, email, role, phone, createdAt }`; `400`: validación; `409`: conflicto |
| `POST /api/v1/auth/signin` | `{ "email": "...", "password": "..." }`                                                      | `200`: `{ accessToken, tokenType, expiresIn }`; `400`: validación; `401`: credenciales inválidas     |
| `GET /api/v1/auth/me`      | `Authorization: Bearer <accessToken>`                                                        | `200`: perfil con la misma forma que signup; `401`: autenticación inválida; `403`: acceso denegado   |

`expiresIn` indica la duración del token en segundos. La API recorta los espacios del correo y del nombre de usuario, pero no de la contraseña. Para iniciar sesión, el correo es obligatorio, válido y de hasta 256 caracteres; la contraseña es obligatoria y de hasta 128. Para registro, el nombre es obligatorio y de hasta 50 caracteres, el correo sigue las mismas reglas, la contraseña debe tener entre 12 y 128 caracteres y el teléfono, si se proporciona, hasta 20. La validación de la API sigue siendo la autoridad. Las respuestas de error pueden tener formato Problem Details o Validation Problem Details; no debe suponerse que todos los errores incluyen mensajes por campo.

## Comportamiento requerido

### Acceso y registro

- Sustituir el avatar fijo del encabezado por un acceso a la cuenta. Sin sesión, ofrecer iniciar sesión y registrarse; con sesión, mostrar la identidad obtenida de la API y una opción para cerrar sesión. Evitar mostrar una identidad de ejemplo durante la carga.
- Proporcionar formularios accesibles y adaptables a móvil para correo y contraseña, y para registro añadir nombre de usuario y teléfono opcional. Etiquetar los campos, usar tipos y atributos de autocompletado apropiados, permitir operar con teclado y asociar errores con sus campos.
- Validar los datos antes de enviar según las reglas anteriores, sin modificar la contraseña. Mostrar estados de envío y deshabilitar envíos duplicados. Conservar los valores no sensibles ante errores y no mostrar ni registrar contraseñas o tokens.
- Enviar el registro a `signup`. Un `201` crea la cuenta pero no inicia sesión: informar del éxito y dirigir al inicio de sesión, conservando como máximo el correo. Mostrar un mensaje de conflicto para `409` y errores de validación para `400`.
- Para iniciar sesión, configurar un proveedor Credentials de Auth.js que llame a `signin` desde el servidor. Tras recibir el token, consultar `me` con Bearer y establecer la sesión solamente si ambas operaciones tienen éxito. Tratar correo desconocido y contraseña incorrecta con el mismo mensaje genérico. Distinguir errores de validación de fallos de red o del servidor y ofrecer reintento sin revelar detalles internos.
- Tras iniciar sesión, volver a una ruta interna válida solicitada previamente o, en su ausencia, a la página principal del idioma actual. Rechazar destinos externos o inseguros. Mantener el idioma también al navegar entre registro e inicio de sesión y al cerrar sesión.

### Sesión y solicitudes protegidas

- Mantener el token de la API y su vencimiento en la sesión JWT cifrada de Auth.js, accesible únicamente desde el servidor mediante la cookie segura y HttpOnly de Auth.js. No exponer el token en la sesión enviada al navegador, almacenamiento local, URL o registros. La sesión pública solo debe contener los datos de perfil necesarios para la interfaz.
- Calcular el vencimiento a partir de `expiresIn` al recibir el token y comprobarlo en el servidor antes de usarlo; la duración de la sesión web no debe prolongar la validez del token de la API. No existe endpoint de renovación: al vencer o recibir `401` de una llamada protegida, tratar la sesión como expirada, limpiar el estado de autenticación y pedir que se inicie sesión de nuevo. Evitar bucles de redirección. Un `403` se presenta como acceso denegado, sin tratarlo automáticamente como expiración.
- Usar `me` para obtener el perfil inicial y verificarlo cuando se requiera información actual o una operación protegida; no convertir un fallo temporal de red o `5xx` en credenciales incorrectas ni en cierre de sesión. El estado autenticado no garantiza por sí solo autorización para una operación.
- Las llamadas protegidas desde el servidor deben adjuntar `Authorization: Bearer <accessToken>` usando el mecanismo existente de `fetcher`, respetando `skipAuth`. Las operaciones públicas de autenticación deben evitar dependencia circular de la sesión y no enviar un token anterior. No cachear solicitudes ni respuestas de autenticación o datos privados entre usuarios; evitar reintentos automáticos de operaciones de escritura que puedan duplicarlas.
- Cerrar sesión elimina la sesión local de Auth.js y actualiza el encabezado. La API no ofrece revocación ni logout: un token ya emitido permanece válido hasta su vencimiento. No prometer cierre de otras sesiones ni revocación inmediata.

### Localización y configuración

- Añadir todos los textos de interfaz y errores en los archivos de mensajes de los idiomas existentes, manteniendo las claves sincronizadas. No mostrar mensajes técnicos crudos de la API.
- Usar `API_URL` del servidor y configurar `AUTH_SECRET` por entorno, sin incluir secretos en el repositorio. Definir explícitamente cómo funciona la autenticación con `API_MODE=mock`: el modo de productos no debe simular un inicio de sesión exitoso ni impedir accidentalmente conectar con la API real.

## Alcance

Incluye integración de registro, inicio y cierre de sesión, perfil mínimo en el encabezado, expiración, manejo de errores, traducciones y conexión de solicitudes protegidas desde el servidor. Se reutilizan Auth.js, la estructura de rutas con locale y los componentes existentes cuando corresponda.

Quedan fuera recuperación o cambio de contraseña, verificación de correo, proveedores externos, renovación o revocación de tokens y gestión completa del perfil. No se deben presentar opciones que aparenten funcionar para estas características.

## Criterios de aceptación

- [ ] Una cuenta válida se registra mediante `signup`; el éxito no crea una sesión y los errores `400` y `409` tienen respuesta comprensible.
- [ ] Credenciales válidas producen una llamada a `signin`, una consulta autorizada a `me` y una sesión que muestra el usuario real; credenciales incorrectas producen un mensaje genérico y ninguna sesión.
- [ ] Las validaciones del formulario respetan los límites del contrato; los espacios de la contraseña se conservan.
- [ ] Una sesión sigue disponible al recargar mientras el token sea válido; al expirar o ante `401` de una operación protegida se solicita iniciar sesión otra vez, sin bucles. Un `403` muestra acceso denegado.
- [ ] Un fallo de red o del servidor informa del problema y permite reintentar sin confundirse con credenciales inválidas ni invalidar una sesión por sí solo.
- [ ] El token nunca aparece en la sesión accesible al cliente, el almacenamiento local, las URL ni los registros; las respuestas privadas no se comparten mediante caché.
- [ ] Cerrar sesión actualiza la interfaz y elimina la sesión local; se respeta la limitación de revocación de la API.
- [ ] Formularios, estados de carga y errores funcionan con teclado, en móvil y en todos los idiomas disponibles; las redirecciones conservan el locale y aceptan solo destinos internos.
- [ ] Se verifican los flujos con API disponible y no disponible, registro duplicado, credenciales incorrectas, token vencido, `401` y `403`; se ejecutan lint, comprobación de tipos, build y `check-messages` de la web.

## Referencias

- `apps/api/NovaKart.WebApi/Endpoints/v1/Authentication/AuthenticationEndpoints.cs` y validadores en `NovaKart.Application/Features/Authentication/`.
- `apps/web/src/auth.ts`, `src/config/api/fetcher.ts`, `src/components/layout/store-header.tsx` y `.env.example`.
