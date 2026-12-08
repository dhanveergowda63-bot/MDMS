import type { ButtonHTMLAttributes, ReactNode } from "react";
import "./ui.css";
import { useTranslation } from "../../i18n/useTranslation";

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: "primary" | "secondary" | "ghost" | "danger";
  size?: "sm" | "md";
  icon?: ReactNode;
}

export default function Button({
  variant = "secondary",
  size = "md",
  icon,
  className = "",
  type = "button",
  children,
  ...rest
}: ButtonProps) {
  const { tn } = useTranslation();
  return (
    <button type={type} className={`btn btn--${variant} btn--${size} ${className}`} {...rest}>
      {icon}
      {tn(children)}
    </button>
  );
}
