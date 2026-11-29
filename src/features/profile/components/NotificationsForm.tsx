import { RotateCcw, Save } from "lucide-react";
import Toggle from "../../../shared/components/forms/Toggle";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import type { NotificationPrefs } from "../types/profile";
import { NOT_SAVED_NOTE } from "./constants";

// Notifications tab: which channels the user hears from us on.
export default function NotificationsForm({ initial }: { initial: NotificationPrefs }) {
  const { showToast } = useToast();
  // Toggles cannot be invalid, so validation always passes.
  const { values, setField, handleSubmit, reset } = useForm(initial, () => ({}));

  return (
    <form onSubmit={handleSubmit(() => showToast(`Notification preferences noted. ${NOT_SAVED_NOTE}`, "info"))}>
      <div className="profile__narrow">
        <Toggle
          label="Email notifications"
          description="Bills, payment reminders and account updates by email."
          checked={values.email}
          onChange={(checked) => setField("email", checked)}
        />
        <Toggle
          label="SMS notifications"
          description="Due dates, outages and high-usage alerts by text message."
          checked={values.sms}
          onChange={(checked) => setField("sms", checked)}
        />
      </div>
      <div className="row profile__actions">
        <Button type="submit" variant="primary" icon={<Save size={16} />}>
          Save preferences
        </Button>
        <Button icon={<RotateCcw size={16} />} onClick={() => reset()}>
          Reset
        </Button>
      </div>
    </form>
  );
}
