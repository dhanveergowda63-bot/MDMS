import { useState } from "react";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { useForm } from "../../../shared/hooks/useForm";
import { errorMessage } from "../../../shared/utils/format";
import { createCustomer } from "../services/customerService";
import { validateCustomerForm } from "../utils/validation";
import type { CustomerFormValues } from "../types/zone";

interface CustomerFormModalProps {
  zoneName: string;
  onClose: () => void;
  onSaved: () => void; // reload the list
}

// There is no registration page: the zone admin creates customer accounts (POST /users).
export default function CustomerFormModal({ zoneName, onClose, onSaved }: CustomerFormModalProps) {
  const { showToast } = useToast();
  const [saving, setSaving] = useState(false);
  const { values, errors, setField, handleSubmit } = useForm<CustomerFormValues>(
    { name: "", email: "", phone: "" },
    validateCustomerForm,
  );

  const submit = handleSubmit(async (v) => {
    setSaving(true);
    try {
      const created = await createCustomer({ name: v.name.trim(), email: v.email.trim(), phone: v.phone.trim() });
      showToast(`Customer ${created.name} added.`, "success");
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
      title="Add customer"
      footer={
        <>
          <Button onClick={onClose} disabled={saving}>Cancel</Button>
          <Button variant="primary" type="submit" form="customer-form" disabled={saving}>
            {saving ? "Adding…" : "Add customer"}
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
        <p className="field__hint">
          The customer is added to zone <strong>{zoneName}</strong> and sets a password from an email link (the
          email comes in a later step). Assign meters from Meter Management.
        </p>
      </form>
    </Modal>
  );
}
