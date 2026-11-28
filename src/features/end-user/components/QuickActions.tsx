import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import "./endUser.css";

export interface QuickAction {
  label: string;
  to: string;
  icon: ReactNode;
  primary?: boolean;
}

// A row of shortcut buttons. They are links (they change the page), styled as buttons.
export default function QuickActions({ actions }: { actions: QuickAction[] }) {
  return (
    <section className="card">
      <h2 className="card__title">Quick actions</h2>
      <div className="quick-actions">
        {actions.map((a) => (
          <Link
            key={a.label}
            to={a.to}
            className={`btn btn--md ${a.primary ? "btn--primary" : "btn--secondary"}`}
          >
            {a.icon}
            {a.label}
          </Link>
        ))}
      </div>
    </section>
  );
}
