import { useState } from "react";
import { RotateCcw, Save } from "lucide-react";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import type { ProfileFormValues } from "../types/profile";
import { useAuth } from "../../../shared/auth/auth-context";
import { errorMessage } from "../../../shared/utils/format";
import { updateProfile } from "../services/profileService";
import { validateProfile } from "../utils/validation";
import { useTranslation } from "../../../shared/i18n/useTranslation";

// Profile tab: name and phone are saved with PUT /me; the email is the login and stays read-only.
export default function ProfileForm({ initial, onSaved }: { initial: ProfileFormValues; onSaved: () => void }) {
  const { showToast } = useToast();
  const { updateUser } = useAuth();
  const { t } = useTranslation();
  const [saved, setSaved] = useState(initial);
  const [saving, setSaving] = useState(false);
  const { values, errors, setField, handleSubmit, reset } = useForm(saved, validateProfile);

  const save = async (v: ProfileFormValues) => {
    setSaving(true);
    try {
      const user = await updateProfile({ name: v.name.trim(), phone: v.phone.trim() });
      const next = { name: user.name, email: user.email, phone: user.phone };
      setSaved(next);
      reset(next);
      updateUser({ name: user.name });
      onSaved();
      showToast("Profile saved.", "success");
    } catch (error) {
      showToast(errorMessage(error), "error");
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={handleSubmit((v) => void save(v))} noValidate>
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
          readOnly
          title={t("The email is your login and cannot be changed here.")}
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
