import type { ReactNode } from "react";
import "./ui.css";
import { useTranslation } from "../../i18n/useTranslation";

interface PageHeaderProps {
  title: ReactNode;
  subtitle?: ReactNode;
  actions?: ReactNode;
}

export default function PageHeader({ title, subtitle, actions }: PageHeaderProps) {
  const { tn } = useTranslation();
  return (
    <div className="page-header">
      <div>
        <h1 className="page-header__title">{tn(title)}</h1>
        {subtitle && <p className="page-header__subtitle">{tn(subtitle)}</p>}
      </div>
      {actions && <div className="page-header__actions no-print">{actions}</div>}
    </div>
  );
}
