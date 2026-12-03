import { useState } from "react";
import { RotateCcw, Save } from "lucide-react";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import { apiFieldErrors, isConflict } from "../../../services/api";
import { saveProfile } from "../services/profileService";
import type { ProfileFormValues } from "../types/profile";
import { validateProfile } from "../utils/validation";

// Profile tab: name, email and phone, saved with PUT /api/v1/users/{id}/profile.
export default function ProfileForm({ userId, initial }: { userId: string; initial: ProfileFormValues }) {
  const { showToast } = useToast();
  // The last saved values: "Reset" goes back to these.
  const [saved, setSaved] = useState(initial);
  const [saving, setSaving] = useState(false);
  const { values, errors, setField, handleSubmit, reset, setServerErrors } = useForm(saved, validateProfile);

  const submit = handleSubmit(async (v) => {
    setSaving(true);
    try {
      const user = await saveProfile(userId, v);
      const next = { name: user.name, email: user.email, phone: user.phone };
      setSaved(next);
      reset(next);
      showToast("Profile saved.", "success");
    } catch (error) {
      const fieldErrors = apiFieldErrors(error);
      if (isConflict(error)) setServerErrors({ email: "Another account already uses this email." });
      else if (fieldErrors) setServerErrors(fieldErrors);
      else showToast("Could not save your profile. Please try again.", "error");
    } finally {
      setSaving(false);
    }
  });

  return (
    <form onSubmit={submit} noValidate>
      <div className="form-grid">
        <Input
          label="Full name"
          autoComplete="name"
          value={values.name}
          onChange={(e) => setField("name", e.target.value)}
          error={errors.name}
        />
        <Input
          label="Email"
          type="email"
          autoComplete="email"
          value={values.email}
          onChange={(e) => setField("email", e.target.value)}
          error={errors.email}
        />
        <Input
          label="Phone"
          type="tel"
          autoComplete="tel"
          value={values.phone}
          onChange={(e) => setField("phone", e.target.value)}
          error={errors.phone}
        />
      </div>
      <div className="row profile__actions">
        <Button type="submit" variant="primary" icon={<Save size={16} />} disabled={saving}>
          {saving ? "Saving…" : "Save changes"}
        </Button>
        <Button icon={<RotateCcw size={16} />} onClick={() => reset(saved)} disabled={saving}>
          Reset
        </Button>
      </div>
    </form>
  );
}
