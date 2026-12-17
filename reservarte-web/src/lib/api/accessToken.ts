/**
 * Access token en memoria (H-64): este módulo es la ÚNICA copia.
 *
 * El token ya no se persiste en `localStorage['authToken']`: vive solo durante
 * la carga de la página y se recupera al recargar con la cookie httpOnly del
 * refresh token (`authStore.restoreSession()`). El interceptor de peticiones
 * de `client.ts` lo lee con `getAccessToken()` para adjuntar el `Authorization:
 * Bearer`.
 */
let accessToken: string | null = null;

export function getAccessToken(): string | null {
  return accessToken;
}

export function setAccessToken(token: string | null): void {
  accessToken = token;
}

/**
 * Renovación de la sesión (1an3cktg5zj): devuelve el access token nuevo o
 * null si no se pudo (cookie de refresh inválida o caducada, error de red,
 * respuesta sin token).
 */
export type SessionRefresher = () => Promise<string | null>;

// Registro desacoplado del store: `client.ts` renueva ante un 401 llamando a
// `getSessionRefresher()` sin importar `authStore` —importarlo crearía el
// ciclo client → store → auth.api → client. Lo registra `main.ts`, donde la
// instancia de Pinia ya existe.
let sessionRefresher: SessionRefresher | null = null;

export function setSessionRefresher(refresher: SessionRefresher | null): void {
  sessionRefresher = refresher;
}

export function getSessionRefresher(): SessionRefresher | null {
  return sessionRefresher;
}
