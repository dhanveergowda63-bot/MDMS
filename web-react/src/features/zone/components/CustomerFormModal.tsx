import { useState } from "react";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { useForm } from "../../../shared/hooks/useForm";
import type { User } from "../../../shared/types/models";
import { errorMessage } from "../../../shared/utils/format";
import { createCustomer, updateUser } from "../services/customerService";
import { validateCustomerForm } from "../utils/validation";
import type { CustomerFormValues } from "../types/zone";
import { useTranslation } from "../../../shared/i18n/useTranslation";

interface CustomerFormModalProps {
  zoneName?: string; // shown when adding
  user?: User; // edit mode when given (a customer, or a zone admin for the enterprise)
  onClose: () => void;
  onSaved: () => void; // reload the list
}

// There is no registration page: the zone admin creates customer accounts (POST /users).
// Edit: PUT /users/{id}.
export default function CustomerFormModal({ zoneName, user, onClose, onSaved }: CustomerFormModalProps) {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const [saving, setSaving] = useState(false);
  const editing = user !== undefined;
  const noun = t(user?.role === "zone_admin" ? "Zone admin" : "Customer");
  const { values, errors, setField, handleSubmit } = useForm<CustomerFormValues>(
    { name: user?.name ?? "", email: user?.email ?? "", phone: user?.phone ?? "" },
    validateCustomerForm,
  );

  const submit = handleSubmit(async (v) => {
    setSaving(true);
    try {
      const body = { name: v.name.trim(), email: v.email.trim(), phone: v.phone.trim() };
      const saved = editing ? await updateUser(user.id, body) : await createCustomer(body);
      showToast(t(editing ? "{noun} {name} saved." : "{noun} {name} added.", { noun, name: saved.name }), "success");
      onSaved();
      onClose();
    } catch (error) {
      // e.g. 409: the email is already taken
      showToast(errorMessage(error), "error");
      setSaving(false);
    }
  });

  return (
    <Modal
      open
      onClose={onClose}
      title={editing ? t("Edit {noun} {id}", { noun: noun.toLowerCase(), id: user.id }) : "Add customer"}
      footer={
        <>
          <Button onClick={onClose} disabled={saving}>Cancel</Button>
          <Button variant="primary" type="submit" form="customer-form" disabled={saving}>
            {saving ? "Saving…" : editing ? "Save changes" : "Add customer"}
          </Button>
        </>
      }
    >
      <form id="customer-form" onSubmit={submit} noValidate>
        <Input
          label="Full name"
          value={values.name}
          onChange={(e) => setField("name", e.target.value)}
          error={errors.name}
          autoComplete="off"
        />
        <div className="form-grid">
          <Input
            label="Email"
            type="email"
            placeholder="name@example.com"
            value={values.email}
            onChange={(e) => setField("email", e.target.value)}
            error={errors.email}
            autoComplete="off"
          />
          <Input
            label="Phone"
            type="tel"
            placeholder="+91 9876543210"
            value={values.phone}
            onChange={(e) => setField("phone", e.target.value)}
            error={errors.phone}
            autoComplete="off"
          />
        </div>
        {!editing && (
          <p className="field__hint">
            {t(
              "The customer is added to zone {zone} and sets a password from an email link (the email comes in a later step). Assign meters from Meter Management.",
              { zone: zoneName ?? "" },
            )}
          </p>
        )}
      </form>
    </Modal>
  );
}
