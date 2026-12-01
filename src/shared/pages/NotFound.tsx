import { Link } from "react-router-dom";
import { SearchX } from "lucide-react";
import StatusPage from "./StatusPage";

export default function NotFound() {
  return (
    <StatusPage
      code="404"
      icon={<SearchX size={30} />}
      title="Page not found"
      message="The address you opened does not exist, or the page has moved."
    >
      <Link to="/login" className="btn btn--primary btn--md">
        Go to login
      </Link>
    </StatusPage>
  );
}
