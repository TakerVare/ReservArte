import { z } from 'zod';

/**
 * Cambio de contraseña de la propia cuenta (1an3ckthc99). La política de la
 * nueva replica el ChangeAccountPasswordRequestValidator del backend: mínimo 8
 * con mayúscula, minúscula, dígito y símbolo. Mantener alineada con el backend.
 */
export const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'La contraseña actual es obligatoria.'),
    newPassword: z
      .string()
      .min(8, 'La contraseña debe tener al menos 8 caracteres.')
      .regex(/[A-Z]/, 'Debe contener al menos una mayúscula.')
      .regex(/[a-z]/, 'Debe contener al menos una minúscula.')
      .regex(/[0-9]/, 'Debe contener al menos un dígito.')
      .regex(/[^a-zA-Z0-9]/, 'Debe contener al menos un símbolo.'),
    confirmPassword: z.string().min(1, 'Repite la nueva contraseña.'),
  })
  .refine((data) => data.newPassword === data.confirmPassword, {
    message: 'Las contraseñas no coinciden.',
    path: ['confirmPassword'],
  });

export type ChangePasswordFormValues = z.infer<typeof changePasswordSchema>;
