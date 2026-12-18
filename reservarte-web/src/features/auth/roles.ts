import type { UserRole } from '@features/auth/types/auth.types';

/**
 * Grupos de roles de la SPA (1an3cktg5zm), espejo de los `[Authorize(Roles = …)]`
 * del backend: la seguridad está en la API; la SPA solo protege la navegación
 * y el aterrizaje con estos grupos.
 */

/** Roles con gestión (empleados, clientes, catálogo de escritura, configuración). */
export const MANAGEMENT_ROLES: readonly UserRole[] = ['Admin', 'Manager'];

/** Todo el personal del centro: personal de gestión más empleadas. */
export const STAFF_ROLES: readonly UserRole[] = ['Admin', 'Manager', 'Employee'];

/** `true` solo si `role` está en `allowed`; sin rol (nulo o `undefined`) → `false`. */
export function hasRole(role: UserRole | null | undefined, allowed: readonly UserRole[]): boolean {
  return role !== undefined && role !== null && allowed.includes(role);
}

/**
 * Destino tras iniciar sesión (1an3cktg5zm): el personal aterriza en el listado
 * de Citas, el resto en Mis citas.
 */
export function homeRouteFor(
  role: UserRole | null | undefined
): 'appointments' | 'my-appointments' {
  return hasRole(role, STAFF_ROLES) ? 'appointments' : 'my-appointments';
}
