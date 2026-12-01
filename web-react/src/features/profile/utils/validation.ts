import type { FormErrors } from "../../../shared/hooks/useForm";
import { passwordRules, validateEmail } from "../../auth/utils/validation";
import type { ProfileFormValues, SecurityFormValues } from "../types/profile";

// Indian mobile number, with or without +91: "+91 9876543210" or "9876543210".
const PHONE_PATTERN = /^(\+91[\s-]?)?[6-9]\d{9}$/;

export function validateProfile(v: ProfileFormValues): FormErrors<ProfileFormValues> {
  const errors: FormErrors<ProfileFormValues> = {};
  const name = v.name.trim();
  if (!name) errors.name = "Name is required";
  else if (name.length < 2) errors.name = "Name must be at least 2 characters";
  else if (!/^[A-Za-z .'-]+$/.test(name)) errors.name = "Use letters, spaces, dots, hyphens or apostrophes only";

  const emailError = validateEmail(v.email);
  if (emailError) errors.email = emailError;

  if (!v.phone.trim()) errors.phone = "Phone number is required";
  else if (!PHONE_PATTERN.test(v.phone.replace(/\s+/g, " ").trim()))
    errors.phone = "Enter a 10-digit Indian mobile number, e.g. +91 9876543210";
  return errors;
}

// Same password rules as the Reset password screen (auth feature).
export function validateSecurity(v: SecurityFormValues): FormErrors<SecurityFormValues> {
  const errors: FormErrors<SecurityFormValues> = {};
  if (!v.current) errors.current = "Current password is required";

  if (!v.password) errors.password = "New password is required";
  else if (!passwordRules.every((rule) => rule.test(v.password)))
    errors.password = "Password does not meet all the rules below";
  else if (v.password === v.current) errors.password = "New password must be different from the current one";

  if (!v.confirm) errors.confirm = "Please confirm your new password";
  else if (v.confirm !== v.password) errors.confirm = "Passwords do not match";
  return errors;
}
