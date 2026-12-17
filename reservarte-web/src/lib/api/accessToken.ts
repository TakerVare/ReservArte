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
