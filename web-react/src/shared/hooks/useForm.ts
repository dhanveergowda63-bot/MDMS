import { useState } from "react";
import type { FormEvent } from "react";

export type FormErrors<V> = Partial<Record<keyof V, string>>;

/**
 * Small form helper: errors appear after the first submit and then update
 * while the user types.
 */
export function useForm<V extends object>(initial: V, validate: (values: V) => FormErrors<V>) {
  const [values, setValues] = useState<V>(initial);
  const [errors, setErrors] = useState<FormErrors<V>>({});
  const [submitted, setSubmitted] = useState(false);

  const updateValues = (next: V) => {
    setValues(next);
    if (submitted) setErrors(validate(next));
  };
  const setField = <K extends keyof V>(field: K, value: V[K]) => updateValues({ ...values, [field]: value });
  const setFields = (fields: Partial<V>) => updateValues({ ...values, ...fields });

  const handleSubmit = (onValid: (values: V) => void, onInvalid?: () => void) => (e: FormEvent) => {
    e.preventDefault();
    setSubmitted(true);
    const found = validate(values);
    setErrors(found);
    if (Object.values(found).some(Boolean)) onInvalid?.();
    else onValid(values);
  };

  const reset = (next: V = initial) => {
    setValues(next);
    setErrors({});
    setSubmitted(false);
  };

  // Shows errors only the server can know (e.g. "email already used") under their fields.
  // Keys that are not fields of this form are ignored.
  const setServerErrors = (serverErrors: Record<string, string>) =>
    setErrors((prev) => {
      const next: FormErrors<V> = { ...prev };
      for (const [key, message] of Object.entries(serverErrors)) {
        if (key in values) next[key as keyof V] = message;
      }
      return next;
    });

  return { values, errors, setField, setFields, handleSubmit, reset, setServerErrors };
}
