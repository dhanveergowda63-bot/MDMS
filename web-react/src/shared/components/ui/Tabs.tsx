import type { ReactNode } from "react";
import "./ui.css";
import { useTranslation } from "../../i18n/useTranslation";

export interface TabItem<K extends string> {
  id: K;
  label: ReactNode;
}

interface TabsProps<K extends string> {
  tabs: TabItem<K>[];
  value: K;
  onChange: (id: K) => void;
  label?: string;
}

export default function Tabs<K extends string>({ tabs, value, onChange, label }: TabsProps<K>) {
  const { t, tn } = useTranslation();
  return (
    <div className="tabs" role="tablist" aria-label={label && t(label)}>
      {tabs.map((tab) => (
        <button
          key={tab.id}
          type="button"
          role="tab"
          aria-selected={tab.id === value}
          className={`tabs__tab ${tab.id === value ? "tabs__tab--active" : ""}`}
          onClick={() => onChange(tab.id)}
        >
          {tn(tab.label)}
        </button>
      ))}
    </div>
  );
}
