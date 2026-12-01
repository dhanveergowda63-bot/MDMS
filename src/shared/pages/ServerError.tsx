import { Link } from "react-router-dom";
import { ServerCrash } from "lucide-react";
import Button from "../components/ui/Button";
import StatusPage from "./StatusPage";

// Shown by the router's errorElement when something breaks.
export default function ServerError() {
  return (
    <StatusPage
      code="500"
      icon={<ServerCrash size={30} />}
      title="Something went wrong"
      message="An unexpected error stopped this page from loading. Try again, or go back to the login page."
    >
      <Button variant="primary" onClick={() => window.location.reload()}>
        Try again
      </Button>
      <Link to="/login" className="btn btn--secondary btn--md">
        Go to login
      </Link>
    </StatusPage>
  );
}
