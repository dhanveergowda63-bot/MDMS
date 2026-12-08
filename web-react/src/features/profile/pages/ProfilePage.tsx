import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { CircleAlert } from "lucide-react";
import EmptyState from "../../../shared/components/feedback/EmptyState";
import Loader from "../../../shared/components/feedback/Loader";
import PageHeader from "../../../shared/components/ui/PageHeader";
import Tabs from "../../../shared/components/ui/Tabs";
import { useApi } from "../../../shared/hooks/useApi";
import { useLayoutContext } from "../../../shared/layout/layout-context";
import { roleLabels } from "../../../shared/layout/menuConfig";
import { useCurrentUser } from "../../../shared/auth/auth-context";
import { errorMessage } from "../../../shared/utils/format";
import NotificationsForm from "../components/NotificationsForm";
import ProfileForm from "../components/ProfileForm";
import SecurityForm from "../components/SecurityForm";
import { getNotificationPrefs, getProfile } from "../services/profileService";
import type { ProfileTab } from "../types/profile";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "../components/profile.css";

const tabs: { id: ProfileTab; label: string }[] = [
  { id: "profile", label: "Profile" },
  { id: "security", label: "Security" },
  { id: "notifications", label: "Notifications" },
];
const isTab = (value: string | null): value is ProfileTab => tabs.some((t) => t.id === value);

// One page for all three roles: the signed-in user's own profile.
export default function ProfilePage() {
  const { role } = useLayoutContext();
  const account = useCurrentUser();
  const { t } = useTranslation();

  // The open tab lives in the address (/profile?tab=notifications), so links can open a tab.
  const [params, setParams] = useSearchParams();
  const tabParam = params.get("tab");
  const tab: ProfileTab = isTab(tabParam) ? tabParam : "profile";
  // Bumped after a save, so switching tabs does not show the details loaded before it.
  const [version, setVersion] = useState(0);

  const data = useApi(
    async (signal) => {
      const [user, prefs] = await Promise.all([getProfile(signal), getNotificationPrefs(signal)]);
      return { user, prefs };
    },
    `profile:${account.id}:${version}`,
  );

  let content;
  if (data.error) {
    content = (
      <EmptyState
        tone="error"
        icon={<CircleAlert size={28} />}
        title="Could not load your profile"
        message={errorMessage(data.error)}
      />
    );
  } else if (!data.data) {
    content = <Loader label="Loading your profile…" />;
  } else if (tab === "profile") {
    const { name, email, phone } = data.data.user;
    // key: start a fresh form if a different account is shown.
    content = <ProfileForm key={account.id} initial={{ name, email, phone }} onSaved={() => setVersion((v) => v + 1)} />;
  } else if (tab === "security") {
    content = <SecurityForm />;
  } else {
    content = <NotificationsForm key={account.id} initial={data.data.prefs} />;
  }

  return (
    <div className="page">
      <PageHeader
        title="Profile & settings"
        subtitle={`${account.name} · ${t(roleLabels[role])}${data.data ? ` · ${data.data.user.id}` : ""}`}
      />
      <section className="card">
        <Tabs<ProfileTab>
          label="Profile sections"
          tabs={tabs}
          value={tab}
          onChange={(next) => setParams(next === "profile" ? {} : { tab: next }, { replace: true })}
        />
        {content}
      </section>
    </div>
  );
}
