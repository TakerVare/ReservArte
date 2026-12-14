import { describe, expect, it } from 'vitest';
import { loginSchema } from '../login.schema';

/** Mensajes de error de un campo concreto. */
function errorsFor(input: unknown, field: string): string[] {
  const result = loginSchema.safeParse(input);
  if (result.success) return [];
  return result.error.issues.filter((i) => i.path.join('.') === field).map((i) => i.message);
}

describe('loginSchema', () => {
  it('acepta email y contraseña válidos', () => {
    expect(loginSchema.safeParse({ email: 'ana@example.com', password: 'x' }).success).toBe(true);
  });

  it('rechaza el email vacío', () => {
    expect(errorsFor({ email: '', password: 'x' }, 'email')).toContain('El email es obligatorio.');
  });

  it('rechaza el email sin formato', () => {
    expect(errorsFor({ email: 'ana@', password: 'x' }, 'email')).toContain(
      'El email no tiene un formato válido.'
    );
  });

  it('rechaza la contraseña vacía', () => {
    expect(errorsFor({ email: 'ana@example.com', password: '' }, 'password')).toEqual([
      'La contraseña es obligatoria.',
    ]);
  });
});
