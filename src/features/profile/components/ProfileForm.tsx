import { RotateCcw, Save } from "lucide-react";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import type { ProfileFormValues } from "../types/profile";
import { validateProfile } from "../utils/validation";
import { NOT_SAVED_NOTE } from "./constants";

// Profile tab: name, email and phone, filled from the user's record.
export default function ProfileForm({ initial }: { initial: ProfileFormValues }) {
  const { showToast } = useToast();
  const { values, errors, setField, handleSubmit, reset } = useForm(initial, validateProfile);

  return (
    <form onSubmit={handleSubmit(() => showToast(`Profile details are valid. ${NOT_SAVED_NOTE}`, "info"))} noValidate>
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
        <Button type="submit" variant="primary" icon={<Save size={16} />}>
          Save changes
        </Button>
        <Button icon={<RotateCcw size={16} />} onClick={() => reset()}>
          Reset
        </Button>
      </div>
    </form>
  );
}
