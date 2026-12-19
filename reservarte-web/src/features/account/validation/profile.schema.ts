import { z } from 'zod';

/**
 * Datos de la propia cuenta (H-71): nombre y apellidos obligatorios (≤ 100) y
 * teléfono opcional. Replica el validador del PUT /api/v1/account/profile.
 */
export const profileSchema = z.object({
  firstName: z
    .string()
    .trim()
    .min(1, 'El nombre es obligatorio.')
    .max(100, 'El nombre no puede superar los 100 caracteres.'),
  lastName: z
    .string()
    .trim()
    .min(1, 'Los apellidos son obligatorios.')
    .max(100, 'Los apellidos no pueden superar los 100 caracteres.'),
  phone: z
    .string()
    .trim()
    .max(20, 'El teléfono no puede superar los 20 caracteres.')
    .regex(/^[+0-9\s().-]*$/, 'El teléfono solo puede contener dígitos y los signos + ( ) . -')
    .optional()
    .or(z.literal('')),
});

export type ProfileFormValues = z.infer<typeof profileSchema>;
