import { Link } from "react-router-dom";
import { Wrench } from "lucide-react";
import StatusPage from "./StatusPage";

export default function MaintenancePage() {
  return (
    <StatusPage
      icon={<Wrench size={30} />}
      title="We'll be back soon"
      message="MDMS is down for scheduled maintenance. Your data is safe. Please check back in a little while."
    >
      <Link to="/login" className="btn btn--primary btn--md">
        Back to login
      </Link>
    </StatusPage>
  );
}
