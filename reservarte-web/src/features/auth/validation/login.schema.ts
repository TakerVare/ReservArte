import { z } from 'zod';

/**
 * Validación del inicio de sesión: solo presencia de la contraseña (la política
 * es del registro) y email con formato.
 */
export const loginSchema = z.object({
  email: z
    .string()
    .min(1, 'El email es obligatorio.')
    .email('El email no tiene un formato válido.'),
  password: z.string().min(1, 'La contraseña es obligatoria.'),
});

export type LoginFormValues = z.infer<typeof loginSchema>;
