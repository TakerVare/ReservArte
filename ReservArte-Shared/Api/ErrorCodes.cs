namespace ReservArte.Shared.Api;

/// <summary>
/// Catálogo de códigos de error de aplicación error.code (volumen 1 §5.1.2).
/// Prefijo por dominio, MAYUSCULAS_SNAKE_CASE. Lista extensible: los códigos
/// nuevos se añaden aquí y en OpenAPI antes de usarse en producción.
/// </summary>
public static class ErrorCodes
{
    // ── Genéricos ─────────────────────────────────────────────────────────
    /// <summary>HTTP 500 — Error no esperado; no filtrar detalles internos en producción.</summary>
    public const string GenInternalError = "GEN_INTERNAL_ERROR";

    /// <summary>HTTP 404 — Recurso inexistente o no visible para el tenant/usuario.</summary>
    public const string GenNotFound = "GEN_NOT_FOUND";

    /// <summary>
    /// HTTP 401 — Sin autenticación o token inválido/expirado. Lo emite el
    /// evento OnChallenge de JwtBearer en cualquier endpoint [Authorize]
    /// (RA-869f1anz3). Los 401 de login/MFA/refresh llevan sus propios AUTH_*.
    /// </summary>
    public const string GenUnauthorized = "GEN_UNAUTHORIZED";

    /// <summary>
    /// HTTP 403 — Autenticado pero sin permiso. Lo emiten el evento OnForbidden
    /// de JwtBearer ([Authorize(Roles)]) y los servicios con reglas por dato
    /// (p. ej. un Manager que intenta gestionar a un Admin). NO invalida la
    /// sesión: nunca debe entrar en SESSION_ENDING_ERROR_CODES de la SPA.
    /// </summary>
    public const string GenForbidden = "GEN_FORBIDDEN";

    /// <summary>HTTP 409 — Conflicto genérico (versión, duplicado) si no aplica uno más específico.</summary>
    public const string GenConflict = "GEN_CONFLICT";

    /// <summary>HTTP 400 — Entrada inválida; usar error.details por campo.</summary>
    public const string GenValidationFailed = "GEN_VALIDATION_FAILED";

    /// <summary>HTTP 429 — Límite de peticiones excedido.</summary>
    public const string GenRateLimited = "GEN_RATE_LIMITED";

    /// <summary>
    /// HTTP 405 — La ruta existe, pero no admite ese método (RA-869f1k17q). La
    /// cabecera Allow indica los métodos admitidos.
    /// </summary>
    public const string GenMethodNotAllowed = "GEN_METHOD_NOT_ALLOWED";

    // ── Autenticación ─────────────────────────────────────────────────────
    /// <summary>HTTP 401 — Login rechazado (credenciales incorrectas).</summary>
    public const string AuthInvalidCredentials = "AUTH_INVALID_CREDENTIALS";

    /// <summary>HTTP 401 — Refresh token inválido o revocado.</summary>
    public const string AuthRefreshInvalid = "AUTH_REFRESH_INVALID";

    /// <summary>HTTP 400 — Código TOTP o de recuperación incorrecto.</summary>
    public const string AuthMfaInvalid = "AUTH_MFA_INVALID";

    /// <summary>
    /// HTTP 403 — Refresh token en la cookie <c>ra_refresh</c> sin la cabecera
    /// <c>X-Requested-With: ReservArte</c> (anti-CSRF; H-64, D-17). No se rota
    /// ni se borra la cookie.
    /// </summary>
    public const string AuthCsrfRequired = "AUTH_CSRF_REQUIRED";

    /// <summary>
    /// HTTP 409 — La cuenta entra solo con un proveedor social (Google, Apple o
    /// Instagram) y no tiene contraseña local que cambiar (1an3ckthc94). No es
    /// un 401: es un resultado de negocio y la SPA no cierra la sesión.
    /// </summary>
    public const string AuthPasswordNotSet = "AUTH_PASSWORD_NOT_SET";

    // ── Organización / multi-tenant ───────────────────────────────────────
    /// <summary>HTTP 400 — No se resolvió organización (subdominio / cabecera).</summary>
    public const string OrgTenantNotResolved = "ORG_TENANT_NOT_RESOLVED";

    /// <summary>
    /// La organización sí se resolvió, pero no coincide con la de la sesión
    /// (claim organization_id del JWT). Es un 403, no un 400: distinguirlo de
    /// OrgTenantNotResolved permite al cliente saber si debe corregir el
    /// contexto (cabecera/subdominio) o cerrar la sesión.
    /// </summary>
    public const string OrgTenantMismatch = "ORG_TENANT_MISMATCH";

    // ── Citas ─────────────────────────────────────────────────────────────
    /// <summary>HTTP 409 — Transición de estado de cita no permitida (§5.2.2).</summary>
    public const string AptInvalidState = "APT_INVALID_STATE";

    /// <summary>HTTP 409 — Hueco no disponible u overlap.</summary>
    public const string AptSlotUnavailable = "APT_SLOT_UNAVAILABLE";

    /// <summary>
    /// HTTP 409 — La clienta ya tiene una cita activa y no puede reservar otra: debe
    /// modificar la que tiene (H-44).
    /// </summary>
    public const string AptActiveExists = "APT_ACTIVE_EXISTS";

    /// <summary>
    /// HTTP 400 — Enlace del email inexistente, caducado, ya usado o de una cita no confirmada;
    /// mismo mensaje en todos los casos.
    /// </summary>
    public const string AptLinkInvalid = "APT_LINK_INVALID";

    // ── Pagos ─────────────────────────────────────────────────────────────
    /// <summary>HTTP 402/422 — Pasarela rechaza; opcionalmente código Redsys en details (sin datos PCI).</summary>
    public const string PayRedsysDeclined = "PAY_REDSYS_DECLINED";

    // ── Clientes ──────────────────────────────────────────────────────────
    /// <summary>HTTP 403 — Cliente bloqueado para reservar.</summary>
    public const string CustBlocked = "CUST_BLOCKED";

    // ── WhatsApp ──────────────────────────────────────────────────────────
    /// <summary>
    /// HTTP 409 — El centro no tiene una sesión de WAHA que gestionar: sin
    /// fila de configuración, otro proveedor o sin sesión (H-51). No se
    /// llama al servidor de WAHA.
    /// </summary>
    public const string OrgWhatsappNotWaha = "ORG_WHATSAPP_NOT_WAHA";

    /// <summary>
    /// HTTP 409 — El centro usa WAHA pero el operador no le ha asignado
    /// servidor (1an3ckth3vv, A2): no se llama a nada.
    /// </summary>
    public const string OrgWhatsappNoWahaServer = "ORG_WHATSAPP_NO_WAHA_SERVER";

    /// <summary>
    /// HTTP 502 — El servidor de WAHA no está disponible o respondió un
    /// error (H-51): la sesión se gestiona después.
    /// </summary>
    public const string OrgWhatsappUnavailable = "ORG_WHATSAPP_UNAVAILABLE";
}
