import { describe, expect, it } from 'vitest';
import { hasRole, homeRouteFor, MANAGEMENT_ROLES, STAFF_ROLES } from '../roles';

/**
 * Grupos de roles de la SPA (`1an3cktg5zm`), espejo de los `[Authorize(Roles = …)]` del backend.
 * Tests de aceptación escritos por Claude (H-69): no se modifican.
 */
describe('roles', () => {
  it('gestión: Admin y Manager', () => {
    expect([...MANAGEMENT_ROLES].sort()).toEqual(['Admin', 'Manager']);
  });

  it('personal: Admin, Manager y Employee', () => {
    expect([...STAFF_ROLES].sort()).toEqual(['Admin', 'Employee', 'Manager']);
  });

  it.each([
    ['Admin', true, true],
    ['Manager', true, true],
    ['Employee', false, true],
    ['Customer', false, false],
    [null, false, false],
    [undefined, false, false],
  ] as const)('hasRole(%s): gestión %s, personal %s', (role, management, staff) => {
    expect(hasRole(role, MANAGEMENT_ROLES)).toBe(management);
    expect(hasRole(role, STAFF_ROLES)).toBe(staff);
  });

  it.each([
    ['Admin', 'appointments'],
    ['Manager', 'appointments'],
    ['Employee', 'appointments'],
    ['Customer', 'my-appointments'],
    [null, 'my-appointments'],
    [undefined, 'my-appointments'],
  ] as const)('tras iniciar sesión, %s va a %s', (role, route) => {
    expect(homeRouteFor(role)).toBe(route);
  });
});
