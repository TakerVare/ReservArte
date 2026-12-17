import { toRaw } from 'vue';
import { defineStore } from 'pinia';
import type { UserRole } from '@features/auth/types/auth.types';
import { setAccessToken } from '@lib/api/accessToken';
import { jwtSubject } from '@lib/utils/jwt.utils';
import { logout as logoutApi, refreshSession } from '@features/auth/api/auth.api';
import { useOrganizationStore } from './organizationStore';

/** Espejo de UserDto (ReservArte-Application/DTOs/Auth/AuthResponse.cs). */
export interface AuthUser {
  id: number;
  email: string;
  firstName: string;
  lastName: string;
  rol: UserRole;
}

interface LoginPayload {
  user?: AuthUser | null;
  accessToken?: string | null;
  refreshToken?: string | null;
  mfaRequired?: boolean;
  /** Ticket intermedio de 2FA (canjeable en /auth/mfa/verify). */
  mfaTicket?: string | null;
}

/**
 * Clave LEGADA (H-64): antes el access token se guardaba en
 * `localStorage['authToken']`. Ya no se escribe ahí; solo se borra para
 * limpiar restos de versiones anteriores.
 */
const AUTH_TOKEN_KEY = 'authToken';

/**
 * Promesa de `restoreSession` por store (H-64): la recuperación se hace una
 * sola vez por store y por carga, la llame quien la llame (guard o página).
 * La clave es el store en `toRaw`: Pinia puede entregar proxies distintos
 * según quién llame, pero todos envuelven el mismo objeto crudo.
 */
const restorePromises = new WeakMap<object, Promise<void>>();

export const useAuthStore = defineStore('auth', {
  // Nada de la sesión arranca del almacenamiento (H-64): el access token vive
  // solo en memoria (`accessToken.ts`) y la sesión se recupera con la cookie
  // del refresh token (`restoreSession`).
  state: () => ({
    user: null as AuthUser | null,
    accessToken: null as string | null,
    // El refresh token NO se guarda nunca en el cliente: viaja en la cookie
    // httpOnly que el backend fija en el login/registro.
    refreshToken: null as string | null,
    isAuthenticated: false,
    mfaRequired: false,
    mfaTicket: null as string | null,
  }),

  getters: {
    /**
     * Id de la cuenta conectada: el del usuario cargado o, si no hay usuario
     * en el store, el `sub` del token en memoria. Para filtrar «lo mío» en
     * pantalla (RA-869fajbw0); null sin sesión.
     */
    currentUserId: (state): number | null => state.user?.id ?? jwtSubject(state.accessToken),
  },

  actions: {
    /**
     * Registra la sesión tras un login correcto (local u OAuth), o deja la
     * sesión pendiente de 2FA (mfaRequired + mfaTicket, sin tokens) hasta
     * que setMfaVerified() la complete. El token queda solo en memoria
     * (H-64); nada va a `localStorage`.
     */
    login(payload: LoginPayload) {
      this.mfaRequired = payload.mfaRequired ?? false;
      this.mfaTicket = payload.mfaTicket ?? null;

      if (this.mfaRequired) {
        // Pendiente de 2FA: no autentica y no guarda token (el par
        // definitivo llega con setMfaVerified).
        this.accessToken = null;
        setAccessToken(null);
        this.isAuthenticated = false;
        return;
      }

      this.user = payload.user ?? null;
      this.accessToken = payload.accessToken ?? null;
      this.refreshToken = payload.refreshToken ?? null;
      this.isAuthenticated = true;
      setAccessToken(this.accessToken);
    },

    /**
     * Cierre de sesión (H-64): limpia el estado local AL MOMENTO y revoca la
     * cookie de refresh en la API. Si la API falla, la sesión queda cerrada
     * igual. Devuelve la promesa de la API.
     */
    async logout(): Promise<void> {
      this.clearSession();
      try {
        await logoutApi();
      } catch {
        // Un fallo de la revocación no reabre la sesión.
      }
    },

    /**
     * Limpieza de la sesión SOLO local, sin llamar a la API. Para el
     * «Cancelar» del 2FA: todavía no hay cookie de refresh que revocar
     * (el login con mfaRequired solo devolvió el ticket).
     */
    clearSession() {
      this.user = null;
      this.accessToken = null;
      this.refreshToken = null;
      this.isAuthenticated = false;
      this.mfaRequired = false;
      this.mfaTicket = null;
      setAccessToken(null);
      // Resto de la clave legada (H-64).
      localStorage.removeItem(AUTH_TOKEN_KEY);
      // La configuración del centro se vuelve a pedir con la siguiente sesión.
      useOrganizationStore().reset();
    },

    /**
     * Recuperación de la sesión tras recargar (H-64): una sola vez por store
     * y por carga, la llame quien la llame (el guard del router, una página).
     * Llama a `refreshSession()` (cookie httpOnly de refresh) y, si la
     * respuesta trae `accessToken`, inicia la sesión con el usuario que ya
     * incluye (no hace falta /account/me). Cualquier fallo (401, error de
     * red, respuesta sin token) deja la sesión vacía sin lanzar: quien
     * necesite sesión redirigirá a login.
     */
    async restoreSession(): Promise<void> {
      const key = toRaw(this);
      let restore = restorePromises.get(key);
      if (!restore) {
        restore = (async () => {
          // La clave legada no vuelve a usarse (H-64): se borra.
          localStorage.removeItem(AUTH_TOKEN_KEY);
          try {
            const { accessToken, user } = await refreshSession();
            if (!accessToken) return;
            this.login({ user, accessToken });
          } catch {
            // Sesión vacía: no se relanza el error.
          }
        })();
        restorePromises.set(key, restore);
      }
      return restore;
    },

    /**
     * Renovación del access token al recibir un 401 (1an3cktg5zj): llama a
     * `refreshSession()` con la cookie httpOnly del refresh token y rota el
     * access token. Lo usa el interceptor de `client.ts`, que se lo inyecta
     * con `setSessionRefresher()` (sin importarlo: evitaría el ciclo
     * client → store → auth.api → client). Con la respuesta, refresca la
     * sesión con el usuario que trae O el ya cargado (tras recargar, la
     * respuesta puede no traerlo); devuelve el token nuevo. Cualquier fallo
     * (401, error de red, respuesta sin token) devuelve null sin lanzar: el
     * interceptor hará el fin de sesión.
     */
    async refreshAccessToken(): Promise<string | null> {
      try {
        const { accessToken, user } = await refreshSession();
        if (!accessToken) return null;
        // Si la usuaria cerró sesión mientras la renovación estaba en vuelo,
        // no reabrimos la sesión (1an3cktg5zj, revisión).
        if (!this.isAuthenticated) return null;
        this.login({ user: user ?? this.user, accessToken });
        return accessToken;
      } catch {
        return null;
      }
    },

    /**
     * Verificación de 2FA superada: completa la sesión pendiente con el par
     * de tokens y el usuario que devuelve /auth/mfa/verify. A diferencia del
     * login normal, aquí los tokens NO estaban en el store (el login con
     * mfaRequired solo dejó el ticket), así que llegan como parámetro.
     */
    setMfaVerified(payload: {
      user?: AuthUser | null;
      accessToken?: string | null;
      refreshToken?: string | null;
    }) {
      this.user = payload.user ?? null;
      this.accessToken = payload.accessToken ?? null;
      this.refreshToken = payload.refreshToken ?? null;
      this.mfaRequired = false;
      this.mfaTicket = null;
      this.isAuthenticated = true;
      setAccessToken(this.accessToken);
    },
  },
});
