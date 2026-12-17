import axios from 'axios';
import type { InternalAxiosRequestConfig } from 'axios';
import { getAccessToken, setAccessToken, getSessionRefresher } from './accessToken';

// Contrato API (volumen 1 §5.1.1): las respuestas llegan con el envelope
// { success, data, error, meta }. Su manejo corresponde a cada servicio
// de feature, NO a estos interceptores (decisión de la tarea RA-869d7f79y).
//
// Sin baseURL: las rutas son relativas (`/api/...`) y van al mismo origen que
// la SPA (RA-869f6r69b). En desarrollo las reenvía el proxy de Vite
// (`vite.config.ts`, API_PROXY_TARGET); en producción, el servidor que sirve
// la SPA. No hay URL absoluta ni fallback a localhost.
const apiClient = axios.create({
  timeout: Number(import.meta.env.VITE_API_TIMEOUT) || 30000,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Request: adjunta el token Bearer si existe sesión iniciada. El token se lee
// de memoria (`accessToken.ts`, H-64), nunca de `localStorage`.
apiClient.interceptors.request.use(
  (config) => {
    const token = getAccessToken();
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => {
    return Promise.reject(error);
  }
);

// Endpoints de auth cuyo 401 es un resultado de negocio (credenciales/ticket
// inválidos), NO una sesión caducada — no deben disparar la redirección.
const AUTH_ENDPOINTS_WITHOUT_SESSION = [
  '/api/v1/auth/login',
  '/api/v1/auth/mfa/verify',
  '/api/v1/auth/refresh-token',
  // Logout (869f6r6hc): su 401 es «no hay cookie de refresh válida que
  // revocar», un resultado de negocio (la sesión ya está muerta); cerrar de
  // nuevo dispararía otra redirección a /login.
  '/api/v1/auth/logout',
  // Invitación de alta (RA-869f17y68): su 401 significa «enlace caducado o ya
  // usado», no «sesión inválida». Sin esta excepción, el empleado que abre una
  // invitación vencida acaba en /login sin ver el motivo.
  '/api/v1/auth/set-password',
  // Restablecimiento (RA-869f1m12x): mismo caso. Su 401 es «enlace no válido o
  // caducado»; sin la excepción, cualquiera con un enlace vencido —tenga o no
  // sesión— era enviado a /login sin ver el mensaje.
  '/api/v1/auth/reset-password',
];

/**
 * Códigos de `error.code` que invalidan la sesión actual y obligan a volver a
 * login. Se discrimina por CÓDIGO y no por status: un 403 por rol insuficiente
 * (`[Authorize(Roles=…)]` del módulo de Empleados) significa «no tienes
 * permiso», y cerrar la sesión ahí sería un error de UX.
 */
const SESSION_ENDING_ERROR_CODES = [
  // La organización resuelta no coincide con la del JWT: la sesión pertenece a
  // otro tenant y no sirve en este contexto (vol. 1 §5.1.2).
  'ORG_TENANT_MISMATCH',
];

// NO añadir aquí códigos de permiso: `GEN_FORBIDDEN` (el 403 de
// [Authorize(Roles=…)] y de las reglas por dato de los servicios, con envelope
// desde RA-869f1anz3) no invalida la sesión, solo deniega esa operación.
// El 401 de un endpoint protegido también trae envelope (`GEN_UNAUTHORIZED`),
// pero se sigue decidiendo por status: cualquier 401 fuera de los endpoints de
// auth es una sesión que ya no vale, traiga el cuerpo que traiga.

function endSession() {
  setAccessToken(null);

  // Primero se revoca la cookie de refresh (POST /auth/logout con su
  // cabecera anti-CSRF): sin esto, la recarga recuperaría la sesión con la
  // cookie (`restoreSession`). Se ignora su error: la sesión ya está muerta
  // y a /login se vuelve de todos modos.
  apiClient
    .post('/api/v1/auth/logout', undefined, {
      headers: { 'X-Requested-With': 'ReservArte' },
    })
    .catch(() => {
      // Un fallo de la revocación no impide volver a login.
    })
    .finally(() => {
      // `window.location.href` (y no `router.push`) a propósito: la recarga
      // completa descarta el estado en memoria de Pinia, de modo que no hace
      // falta llamar a `authStore.logout()` desde aquí —lo que ataría este
      // módulo al store y crearía una dependencia circular
      // (client → store → client). OJO si algún día se cambia a navegación SPA
      // sin recarga: entonces SÍ habría que limpiar el store explícitamente o
      // quedaría con la sesión anterior.
      window.location.href = '/login';
    });
}

// Petición con su marca de reintento: un 401 en una petición YA repetida
// después de renovar no renueva otra vez — la sesión no se puede salvar
// (1an3cktg5zj).
type RetryableConfig = InternalAxiosRequestConfig & { isRetryAfterRefresh?: boolean };

// Promesa de renovación COMPARTIDA (1an3cktg5zj): varias peticiones que fallen
// a la vez con 401 renuevan UNA sola vez con la cookie del refresh token, se
// repiten todas con el token nuevo, y la promesa se libera al terminar para
// que la caducidad siguiente pueda renovar de nuevo.
let refreshing: Promise<string | null> | null = null;

// Response: 401 en un endpoint protegido → sesión caducada: se renueva el
// access token con la cookie del refresh (el refresher que registra main.ts)
// y se repite la petición una sola vez; sin token nuevo, fin de sesión.
// 403 con código de fin de sesión → fin de sesión directo. El 403, como el
// 401, excluye los endpoints de auth: si el propio /auth/logout respondiera
// ORG_TENANT_MISMATCH, endSession() se volvería a disparar sin fin.
apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const isAuthEndpoint = AUTH_ENDPOINTS_WITHOUT_SESSION.some((path) =>
      error.config?.url?.includes(path)
    );
    const status = error.response?.status;
    const config = error.config as RetryableConfig | undefined;

    if (status === 401 && !isAuthEndpoint) {
      // La petición repetida vuelve a 401 con el token nuevo: renovar no
      // salva la sesión, fin de sesión como hoy. Un 401 sin config tampoco
      // se puede repetir.
      if (!config || config.isRetryAfterRefresh) {
        endSession();
        return Promise.reject(error);
      }

      // Otra petición ya renovó el token mientras esta iba y venía: se
      // repite con el actual, sin renovar otra vez.
      const current = getAccessToken();
      const sent = config.headers.Authorization?.toString();
      if (current && sent && sent !== `Bearer ${current}`) {
        config.headers.Authorization = `Bearer ${current}`;
        config.isRetryAfterRefresh = true;
        return apiClient(config);
      }

      // Sin refresher registrado no hay forma de renovar: fin de sesión.
      const refresher = getSessionRefresher();
      if (!refresher) {
        endSession();
        return Promise.reject(error);
      }

      // Una única renovación por oleada de 401s a la vez: las peticiones que
      // fallen mientras se renueva esperan la misma promesa.
      if (!refreshing) {
        refreshing = Promise.resolve()
          .then(() => refresher())
          .catch(() => null)
          .finally(() => {
            refreshing = null;
          });
      }

      return refreshing.then((token) => {
        if (!token) {
          endSession();
          return Promise.reject(error);
        }
        setAccessToken(token);
        config.headers.Authorization = `Bearer ${token}`;
        config.isRetryAfterRefresh = true;
        return apiClient(config);
      });
    }

    const errorCode = error.response?.data?.error?.code;

    if (status === 403 && !isAuthEndpoint && SESSION_ENDING_ERROR_CODES.includes(errorCode)) {
      endSession();
    }

    return Promise.reject(error);
  }
);

export default apiClient;
