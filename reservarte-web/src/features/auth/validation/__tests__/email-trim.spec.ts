import { describe, it, expect } from 'vitest';
import { forgotPasswordSchema } from '../forgot-password.schema';
import { resetPasswordSchema } from '../reset-password.schema';

describe('email trim validation', () => {
  it('should trim email in forgot password schema', () => {
    const result = forgotPasswordSchema.parse({ email: ' ana@example.com ' });
    expect(result.email).toBe('ana@example.com');
  });

  it('should trim email in reset password schema', () => {
    const result = resetPasswordSchema.parse({
      email: ' ana@example.com ',
      newPassword: 'Password123!',
      confirmPassword: 'Password123!',
    });
    expect(result.email).toBe('ana@example.com');
  });
});
