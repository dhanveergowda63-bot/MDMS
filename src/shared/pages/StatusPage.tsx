import type { ReactNode } from "react";
import "../components/ui/ui.css"; // button styles for the action links
import "./status-page.css";

interface StatusPageProps {
  code?: string; // e.g. "404"
  icon: ReactNode;
  title: string;
  message: string;
  children?: ReactNode; // action buttons or links
}

// One layout for every utility page (404, 500, maintenance, access denied).
export default function StatusPage({ code, icon, title, message, children }: StatusPageProps) {
  return (
    <main className="status-page">
      <div className="status-page__card">
        <span className="status-page__icon" aria-hidden="true">
          {icon}
        </span>
        {code && <p className="status-page__code">{code}</p>}
        <h1 className="status-page__title">{title}</h1>
        <p className="status-page__message">{message}</p>
        {children && <div className="status-page__actions">{children}</div>}
      </div>
    </main>
  );
}