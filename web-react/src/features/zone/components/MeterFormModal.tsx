import { useEffect, useId, useRef, useState } from "react";
import type { FormEvent } from "react";
import { isAxiosError } from "axios";
import { apiFieldErrors, isConflict } from "../../../services/api";
import Modal from "../../../shared/components/feedback/Modal";
import Button from "../../../shared/components/ui/Button";
import Input from "../../../shared/components/forms/Input";
import Select from "../../../shared/components/forms/Select";
import { useToast } from "../../../shared/components/feedback/toast-context";
import { useApi } from "../../../shared/hooks/useApi";
import { useForm } from "../../../shared/hooks/useForm";
import LocationPicker from "../../../shared/maps/LocationPicker";
import { hasCoordinates, parseCoordinate, roundCoordinate } from "../../../shared/maps/geography";
import type { Coordinates } from "../../../shared/maps/geography";
import type { Meter, User } from "../../../shared/types/models";
import { errorMessage } from "../../../shared/utils/format";
import { createCustomer, getZoneCustomerOptions } from "../services/customerService";
import { createMeter, updateMeter } from "../services/meterService";
import { normalizeMeterNumber, validateCustomerForm, validateMeterForm } from "../utils/validation";
import type { CustomerFormValues, MeterFormValues } from "../types/zone";
import { translate } from "../../../shared/i18n/i18n";
import { useTranslation } from "../../../shared/i18n/useTranslation";
import "./meterForm.css";

const tariffOptions = [
  { value: "Domestic", label: "Domestic" },
  { value: "Commercial", label: "Commercial" },
  { value: "Industrial", label: "Industrial" },
];

type MeterForm = MeterFormValues & CustomerFormValues & { ownerMode: "existing" | "new" };
type SaveStage = "customer" | "meter";

function responseError(error: unknown) {
  const status = isAxiosError(error) ? error.response?.status : undefined;
  if (status === 401) return "Your session has expired. Sign in again.";
  if (status === 403) return "You do not have permission to complete this operation.";
  if (status && status >= 500) return translate("The server could not complete the save ({status}).", { status });
  return errorMessage(error);
}

function writeFieldErrors(error: unknown, stage: SaveStage, editing: boolean) {
  const fields = apiFieldErrors(error) ?? {};
  if (stage === "customer") {
    if (isConflict(error)) fields.email = responseError(error);
    return Object.fromEntries(Object.entries(fields).filter(([field]) => ["name", "email", "phone"].includes(field)));
  }
  if (fields.installedOn) fields.installedDate = fields.installedOn;
  if (!editing && fields.meterNumber) fields.meterId = fields.meterNumber;
  if (!editing && isConflict(error)) fields.meterId = responseError(error);
  return Object.fromEntries(Object.entries(fields).filter(([field]) =>
    ["meterId", "ownerId", "address", "tariffCategory", "installedDate", "latitude", "longitude"].includes(field),
  ));
}

interface MeterFormModalProps {
  zoneId: string;
  zoneName: string;
  zoneCenter?: Coordinates;
  meter?: Meter; // edit mode when given
  onClose: () => void;
  onSaved: (meter: Meter) => void;
}

// Add meter: POST /meters. Edit: PUT /meters/{id}.
export default function MeterFormModal({ zoneId, zoneName, zoneCenter, meter, onClose, onSaved }: MeterFormModalProps) {
  const { showToast } = useToast();
  const { t } = useTranslation();
  const formId = useId();
  const formRef = useRef<HTMLFormElement>(null);
  const writeInFlight = useRef(false);
  const [stage, setStage] = useState<SaveStage | null>(null);
  const [saveError, setSaveError] = useState<string>();
  const [focusRequest, requestFocus] = useState(0);
  const [createdCustomer, setCreatedCustomer] = useState<User>();
  const [customerVersion, setCustomerVersion] = useState(0);
  const [pickerOpen, setPickerOpen] = useState(false);
  const editing = meter !== undefined;
  const saving = stage !== null;
  const saveLabel = stage === "customer" ? "Creating customer…" : stage === "meter" ?
    (editing ? "Saving…" : "Registering meter…") : editing ? "Save changes" : "Add meter";
  const refreshCustomers = () => setCustomerVersion((version) => version + 1);
  const customers = useApi((s) => getZoneCustomerOptions(zoneId, s), `customer-options:${zoneId}:${customerVersion}`);
  const ownerOptions = (customers.data ?? [])
    .filter((customer) => customer.zoneId === zoneId && customer.role === "customer" && customer.status === "Active")
    .map((customer) => ({ value: customer.id, label: `${customer.name} (${customer.id})` }));
  if (meter && !ownerOptions.some((option) => option.value === meter.ownerId)) {
    ownerOptions.unshift({ value: meter.ownerId, label: `${meter.ownerName} (${meter.ownerId})` });
  }
  if (createdCustomer && (customers.loading || customers.error) && !ownerOptions.some((option) => option.value === createdCustomer.id)) {
    ownerOptions.unshift({ value: createdCustomer.id, label: `${createdCustomer.name} (${createdCustomer.id})` });
  }

  const { values, errors, setField, setFields, handleSubmit, setServerErrors } = useForm<MeterForm>(
    {
      meterId: meter?.id ?? "",
      ownerId: meter?.ownerId ?? "",
      address: meter?.address ?? "",
      tariffCategory: meter?.tariffCategory ?? "",
      installedDate: meter?.installedDate ?? "",
      latitude: meter?.latitude?.toString() ?? "",
      longitude: meter?.longitude?.toString() ?? "",
      ownerMode: "existing",
      name: "",
      email: "",
      phone: "",
    },
    (v) => {
      const existingOwner = v.ownerMode === "existing";
      const found = validateMeterForm(v, { requireCoordinates: !editing, requireOwner: existingOwner, editing });
      if (existingOwner && v.ownerId && !ownerOptions.some((option) => option.value === v.ownerId)) {
        found.ownerId = "Choose an active customer in this zone.";
      }
      return !existingOwner && !createdCustomer ? { ...found, ...validateCustomerForm(v) } : found;
    },
  );
  const point = { latitude: parseCoordinate(values.latitude), longitude: parseCoordinate(values.longitude) };

  useEffect(() => {
    if (!focusRequest) return;
    const form = formRef.current;
    const target = form?.querySelector<HTMLElement>('[aria-invalid="true"]:not(:disabled)') ??
      form?.querySelector<HTMLElement>("[data-save-error]");
    target?.focus();
  }, [focusRequest]);

  const focusError = () => requestFocus((request) => request + 1);
  const close = () => {
    if (!writeInFlight.current) onClose();
  };

  async function save(v: MeterForm) {
    writeInFlight.current = true;
    setSaveError(undefined);
    let customer = createdCustomer;
    let saveStage: SaveStage = v.ownerMode === "new" && !customer ? "customer" : "meter";
    setStage(saveStage);
    let saved: Meter;
    const location = { latitude: parseCoordinate(v.latitude), longitude: parseCoordinate(v.longitude) };
    const coordinates = hasCoordinates(location)
      ? { latitude: roundCoordinate(location.latitude), longitude: roundCoordinate(location.longitude) }
      : { latitude: null, longitude: null };
    try {
      if (saveStage === "customer") {
        customer = await createCustomer({ name: v.name.trim(), email: v.email.trim(), phone: v.phone });
        setCreatedCustomer(customer);
        refreshCustomers();
        saveStage = "meter";
        setStage(saveStage);
      }
      const ownerId = Number(v.ownerMode === "new" ? customer?.id : v.ownerId);
      if (!Number.isInteger(ownerId) || ownerId < 1 || ownerId > 2_147_483_647) {
        setSaveError("The customer ID could not be confirmed. Choose the saved customer from the list and retry.");
        focusError();
        return;
      }
      const fields = {
        ownerId,
        address: v.address.trim(),
        tariffCategory: v.tariffCategory,
        installedOn: v.installedDate,
        ...coordinates,
      };
      saved = editing
        ? await updateMeter(meter.id, fields)
        : await createMeter({ meterNumber: normalizeMeterNumber(v.meterId), ...fields });
    } catch (error) {
      const fieldErrors = writeFieldErrors(error, saveStage, editing);
      setServerErrors(fieldErrors);
      const duplicateCustomer = saveStage === "customer" && isConflict(error);
      const detail = duplicateCustomer ? "If the customer is in this zone, choose Existing customer to look them up." :
        v.ownerMode === "new" && fieldErrors.ownerId ? fieldErrors.ownerId :
        Object.keys(fieldErrors).length ? "Check the highlighted fields and retry." : responseError(error);
      const prefix = saveStage === "customer" ? "The customer could not be created." :
        customer ? "The customer was created, but the meter could not be saved." : "The meter could not be saved.";
      setSaveError(`${t(prefix)} ${t(detail)}`);
      if (fieldErrors.ownerId || duplicateCustomer) refreshCustomers();
      focusError();
      return;
    } finally {
      writeInFlight.current = false;
      setStage(null);
    }

    const message = t(editing ? "Meter {id} saved." : "Meter {id} added.", { id: saved.id });
    if (coordinates.latitude !== null && (saved.latitude !== coordinates.latitude || saved.longitude !== coordinates.longitude)) {
      showToast(`${message} ${t("The API did not confirm the selected installation location.")}`, "info");
    } else {
      showToast(
        customer && saved.ownerId === customer.id
          ? `${message} ${t("Customer {name} created.", { name: customer.name })}`
          : message,
        "success",
      );
    }
    onSaved(saved);
    onClose();
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!writeInFlight.current) handleSubmit(save, focusError)(event);
  }

  return (
    <Modal
      open
      onClose={close}
      title={editing ? t("Edit meter {id}", { id: meter.id }) : "Add meter"}
      footer={
        <>
          <Button onClick={close} disabled={saving}>Cancel</Button>
          <Button variant="primary" type="submit" form={formId} disabled={saving}>
            {saveLabel}
          </Button>
        </>
      }
    >
      <form id={formId} ref={formRef} onSubmit={submit} noValidate>
        {saveError && <p className="meter-form__error field__error" data-save-error role="alert" tabIndex={-1}>{saveError}</p>}
        <fieldset className="meter-form__fields" disabled={saving}>
          <Input
            label="Meter number"
            placeholder="M-1234"
            value={values.meterId}
            onChange={(e) => setField("meterId", e.target.value)}
            error={errors.meterId}
            readOnly={editing}
          />
          {!editing && (
            <fieldset className="meter-form__assignment">
              <legend className="field__label">{t("Customer assignment")}</legend>
              <div className="row">
                <label>
                  <input
                    type="radio"
                    name={`${formId}-owner`}
                    checked={values.ownerMode === "existing"}
                    onChange={() => setFields({ ownerMode: "existing", ownerId: values.ownerId || createdCustomer?.id || "" })}
                  /> {t("Existing customer")}
                </label>
                <label><input type="radio" name={`${formId}-owner`} checked={values.ownerMode === "new"} onChange={() => setField("ownerMode", "new")} /> {t("Create a new customer")}</label>
              </div>
            </fieldset>
          )}
          {values.ownerMode === "existing" ? (
            <>
              <Select
                label="Owner (customer)"
                placeholder={customers.loading ? "Loading customers…" : "Select a customer"}
                options={ownerOptions}
                value={values.ownerId}
                onChange={(e) => setField("ownerId", e.target.value)}
                error={errors.ownerId}
              />
              {Boolean(customers.error) && (
                <p className="field__error" role="alert">{t("Could not load customers.")} <Button size="sm" onClick={refreshCustomers}>Retry customers</Button></p>
              )}
            </>
          ) : createdCustomer ? (
            <p className="field__hint" role="status">
              {t("Customer {name} was created. The meter will be assigned to this account.", {
                name: `${createdCustomer.name} (${createdCustomer.id})`,
              })}
            </p>
          ) : (
            <>
              <Input label="Full name" value={values.name} onChange={(e) => setField("name", e.target.value)} error={errors.name} autoComplete="off" />
              <div className="form-grid">
                <Input label="Email" type="email" value={values.email} onChange={(e) => setField("email", e.target.value)} error={errors.email} autoComplete="off" />
                <Input label="Phone" type="tel" value={values.phone} onChange={(e) => setField("phone", e.target.value)} error={errors.phone} autoComplete="off" />
              </div>
              <p className="field__hint">
                {t("The customer joins {zone} and sets their password through the existing account setup email.", { zone: zoneName })}
              </p>
            </>
          )}
          <Input
            label="Installation address"
            placeholder="House no., street, area"
            value={values.address}
            onChange={(e) => setField("address", e.target.value)}
            error={errors.address}
          />
          <div className="form-grid">
            <Select
              label="Tariff category"
              placeholder="Select a category"
              options={tariffOptions}
              value={values.tariffCategory}
              onChange={(e) => setField("tariffCategory", e.target.value as MeterFormValues["tariffCategory"])}
              error={errors.tariffCategory}
            />
            <Input
              label="Installed on"
              type="date"
              value={values.installedDate}
              onChange={(e) => setField("installedDate", e.target.value)}
              error={errors.installedDate}
            />
          </div>
          <div className="form-grid">
            <Input
              label="Latitude"
              inputMode="decimal"
              placeholder="12.9141"
              required={!editing}
              value={values.latitude}
              onChange={(e) => setField("latitude", e.target.value)}
              error={errors.latitude}
            />
            <Input
              label="Longitude"
              inputMode="decimal"
              placeholder="74.8560"
              required={!editing}
              value={values.longitude}
              onChange={(e) => setField("longitude", e.target.value)}
              error={errors.longitude}
            />
          </div>
          <div className="mdms-location-picker" inert={saving}>
            {meter && !hasCoordinates(meter) && <p className="field__hint">{t("This meter has no mapped installation location.")}</p>}
            <Button onClick={() => setPickerOpen(!pickerOpen)} aria-expanded={pickerOpen}>
              {pickerOpen ? "Hide location picker" : "Choose on map"}
            </Button>
            {pickerOpen && (
              <>
                <p className="field__hint">{t("Click the map or drag the marker to set the coordinates.")}</p>
                <LocationPicker
                  label={t("Select meter installation location")}
                  initialCenter={zoneCenter}
                  point={hasCoordinates(point) ? point : null}
                  onPick={({ latitude, longitude }) => setFields({ latitude: String(latitude), longitude: String(longitude) })}
                />
              </>
            )}
          </div>
          <p className="field__hint">{t("Assigned zone")} <strong>{zoneName}</strong></p>
        </fieldset>
      </form>
    </Modal>
  );
}
