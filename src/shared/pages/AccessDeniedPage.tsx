import { Link } from "react-router-dom";
import { ShieldAlert } from "lucide-react";
import StatusPage from "./StatusPage";

export default function AccessDeniedPage() {
  return (
    <StatusPage
      code="403"
      icon={<ShieldAlert size={30} />}
      title="Access denied"
      message="You do not have permission to open this page. Sign in with an account that has access."
    >
      <Link to="/login" className="btn btn--primary btn--md">
        Back to login
      </Link>
    </StatusPage>
  );
}
