import { z } from 'zod';

/**
 * Credenciales de Meta del centro. Replica `UpdateWhatsAppSettingsRequestValidator`
 * y `WhatsAppSettingsService`: identificador obligatorio y solo dígitos; el token es
 * obligatorio salvo que ya haya uno guardado (vacío = conservar el guardado).
 */
export function createMetaCredentialsSchema(tokenConfigured: boolean) {
  return z.object({
    metaPhoneNumberId: z
      .string({ required_error: 'Indica el identificador del número.' })
      .trim()
      .min(1, 'Indica el identificador del número.')
      .regex(/^\d*$/, 'El identificador solo lleva dígitos.'),
    metaAccessToken: tokenConfigured
      ? z.string().trim().default('')
      : z
          .string({ required_error: 'Indica el token de acceso.' })
          .trim()
          .min(1, 'Indica el token de acceso.'),
  });
}

export type MetaCredentialsFormValues = z.infer<ReturnType<typeof createMetaCredentialsSchema>>;
