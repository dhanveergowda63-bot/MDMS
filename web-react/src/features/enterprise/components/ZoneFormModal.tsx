import { useState } from "react";
import LocationPicker from "../../../shared/maps/LocationPicker";
import { hasCoordinates, parseCoordinate } from "../../../shared/maps/geography";
import type { ChangeEvent, FormEvent } from "react";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import Input from "../../../shared/components/forms/Input";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { apiFieldErrors } from "../../../services/api";
import { errorMessage } from "../../../shared/utils/format";
import { createZone, updateZone } from "../services/zoneService";
import { emptyZoneForm, validateZone } from "../utils/zoneValidation";
import type { ZoneFormErrors, ZoneFormValues } from "../utils/zoneValidation";
import type { Zone } from "../../../shared/types/models";
import { useTranslation } from "../../../shared/i18n/useTranslation";

const FORM_ID = "zone-form";

interface ZoneFormProps {
  zone: Zone | null;
  onSaving: (saving: boolean) => void;
  onSaved: () => void;
}

function ZoneForm({ zone, onSaving, onSaved }: ZoneFormProps) {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const creating = zone === null;
  const [values, setValues] = useState<ZoneFormValues>(
    zone
      ? {
          ...emptyZoneForm,
          name: zone.name,
          location: zone.location,
          pincode: zone.pincode,
          description: zone.description,
          latitude: zone.latitude?.toString() ?? "",
          longitude: zone.longitude?.toString() ?? "",
        }
      : emptyZoneForm,
  );
  const [errors, setErrors] = useState<ZoneFormErrors>({});
  const [pickerOpen, setPickerOpen] = useState(false);
  const point = { latitude: parseCoordinate(values.latitude), longitude: parseCoordinate(values.longitude) };

  const handleChange = (
    e: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>,
  ) => {
    const { name, value } = e.target;
    setValues((prev) => ({ ...prev, [name]: value }));
    setErrors((prev) => ({ ...prev, [name]: undefined }));
  };

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const found = validateZone(values, creating);
    setErrors(found);
    if (Object.keys(found).length > 0) return;

    const details = {
      name: values.name.trim(),
      location: values.location.trim(),
      pincode: values.pincode.trim(),
      description: values.description.trim(),
      ...point,
    };
    onSaving(true);
    try {
      const saved = creating
        ? await createZone({
            ...details,
            adminName: values.adminName.trim(),
            adminEmail: values.adminEmail.trim(),
            adminPhone: values.adminPhone.trim(),
          })
        : await updateZone(zone.id, details);
      showToast(
        creating
          ? t("Zone {name} added. {admin} gets an email to set a password.", { name: saved.name, admin: saved.adminName })
          : t("Zone {name} saved.", { name: saved.name }),
        "success",
      );
      onSaved();
    } catch (error) {
      // 400: show each message under its field; 409: name or email taken.
      const fieldErrors = apiFieldErrors(error);
      if (fieldErrors && Object.keys(fieldErrors).length) setErrors(fieldErrors as ZoneFormErrors);
      else showToast(errorMessage(error), "error");
      onSaving(false);
    }
  };

  return (
    <form id={FORM_ID} onSubmit={handleSubmit} noValidate>
      <Input
        label="Zone name"
        name="name"
        value={values.name}
        onChange={handleChange}
        error={errors.name}
      />
      <div className="form-grid">
        <Input
          label="Location"
          name="location"
          value={values.location}
          onChange={handleChange}
          error={errors.location}
        />
        <Input
          label="Pincode"
          name="pincode"
          inputMode="numeric"
          maxLength={6}
          value={values.pincode}
          onChange={handleChange}
          error={errors.pincode}
        />
      </div>
      <div className="form-grid">
        <Input
          label="Latitude"
          name="latitude"
          inputMode="decimal"
          placeholder="12.9141"
          value={values.latitude}
          onChange={handleChange}
          error={errors.latitude}
        />
        <Input
          label="Longitude"
          name="longitude"
          inputMode="decimal"
          placeholder="74.8560"
          value={values.longitude}
          onChange={handleChange}
          error={errors.longitude}
        />
      </div>
      <div className="mdms-location-picker">
        <Button onClick={() => setPickerOpen(!pickerOpen)} aria-expanded={pickerOpen}>
          {pickerOpen ? "Use selected coordinates" : "Choose on map"}
        </Button>
        {pickerOpen && (
          <>
            <p className="field__hint">{t("Click the map or drag the marker to set the coordinates.")}</p>
            <LocationPicker point={hasCoordinates(point) ? point : null} onPick={(selected) => {
              setValues((previous) => ({
                ...previous,
                latitude: String(selected.latitude),
                longitude: String(selected.longitude),
              }));
              setErrors((previous) => ({ ...previous, latitude: undefined, longitude: undefined }));
            }} />
          </>
        )}
      </div>
      <div className="field">
        <label htmlFor="zone-description" className="field__label">
          {t("Description")}
        </label>
        <textarea
          id="zone-description"
          name="description"
          rows={3}
          className={`field__input ${errors.description ? "field__input--error" : ""}`}
          value={values.description}
          onChange={handleChange}
          aria-invalid={!!errors.description}
        />
        {errors.description && (
          <p className="field__error" role="alert">
            {t(errors.description)}
          </p>
        )}
      </div>

      {creating ? (
        <>
          <Input
            label="Zone admin name"
            name="adminName"
            value={values.adminName}
            onChange={handleChange}
            error={errors.adminName}
            autoComplete="off"
          />
          <div className="form-grid">
            <Input
              label="Admin email"
              name="adminEmail"
              type="email"
              placeholder="name@example.com"
              value={values.adminEmail}
              onChange={handleChange}
              error={errors.adminEmail}
              autoComplete="off"
            />
            <Input
              label="Admin phone"
              name="adminPhone"
              type="tel"
              placeholder="+91 9876543210"
              value={values.adminPhone}
              onChange={handleChange}
              error={errors.adminPhone}
              autoComplete="off"
            />
          </div>
          <p className="field__hint">
            {t("A zone admin account is created with the zone. The admin sets a password from an email link.")}
          </p>
        </>
      ) : (
        <p className="field__hint">
          {t("Zone admin:")} <strong>{zone.adminName || t("none")}</strong>.{" "}
          {t("Edit the admin's details in User & role management.")}
        </p>
      )}
    </form>
  );
}

interface ZoneFormModalProps {
  open: boolean;
  zone: Zone | null; // null = add a new zone
  onClose: () => void;
  onSaved: () => void; // reload the list
}

// POST /zones (with a new zone admin) or PUT /zones/{id}.
export default function ZoneFormModal({
  open,
  zone,
  onClose,
  onSaved,
}: ZoneFormModalProps) {
  const [saving, setSaving] = useState(false);
  const { t } = useTranslation();

  const close = () => {
    setSaving(false);
    onClose();
  };

  return (
    <Modal
      open={open}
      onClose={saving ? () => {} : close}
      title={zone ? t("Edit {name}", { name: zone.name }) : "Add zone"}
      footer={
        <>
          <Button onClick={close} disabled={saving}>
            Cancel
          </Button>
          <Button
            type="submit"
            form={FORM_ID}
            variant="primary"
            disabled={saving}
          >
            {saving ? "Saving…" : zone ? "Save changes" : "Add zone"}
          </Button>
        </>
      }
    >
      {open && (
        <ZoneForm
          key={zone?.id ?? "new"}
          zone={zone}
          onSaving={setSaving}
          onSaved={() => {
            onSaved();
            close();
          }}
        />
      )}
    </Modal>
  );
}
