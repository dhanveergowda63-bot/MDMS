import { useState } from "react";
import { RotateCcw, Save } from "lucide-react";
import Toggle from "../../../shared/components/forms/Toggle";
import { useToast } from "../../../shared/components/feedback/toast-context";
import Button from "../../../shared/components/ui/Button";
import { useForm } from "../../../shared/hooks/useForm";
import { saveNotificationPrefs } from "../services/profileService";
import type { NotificationPrefs } from "../types/profile";

// Notifications tab: which channels the user hears from us on.
// Saved with PUT /api/v1/users/{id}/notification-preferences, so they load back next time.
export default function NotificationsForm({ userId, initial }: { userId: string; initial: NotificationPrefs }) {
  const { showToast } = useToast();
  const [saved, setSaved] = useState(initial);
  const [saving, setSaving] = useState(false);
  // Toggles cannot be invalid, so validation always passes.
  const { values, setField, handleSubmit, reset } = useForm(saved, () => ({}));

  const submit = handleSubmit(async (v) => {
    setSaving(true);
    try {
      const next = await saveNotificationPrefs(userId, v);
      setSaved(next);
      reset(next);
      showToast("Notification preferences saved.", "success");
    } catch {
      showToast("Could not save your preferences. Please try again.", "error");
    } finally {
      setSaving(false);
    }
  });

  return (
    <form onSubmit={submit}>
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
        <Button type="submit" variant="primary" icon={<Save size={16} />} disabled={saving}>
          {saving ? "Saving…" : "Save preferences"}
        </Button>
        <Button icon={<RotateCcw size={16} />} onClick={() => reset(saved)} disabled={saving}>
          Reset
        </Button>
      </div>
    </form>
  );
}
