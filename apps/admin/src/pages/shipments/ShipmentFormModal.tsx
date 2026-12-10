import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal, Select } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Shipment = Schema<"ShipmentDto">;
type Hub = Schema<"HubDto">;

interface ShipmentFormValues {
  hubId: string;
  vehicleNumber: string;
  truckDriverName: string;
  truckDriverPhone: string;
}

interface Props {
  cycleId: string;
  hubs: Hub[];
  // null = a new truck; otherwise the truck being changed (its hub can't change).
  shipment: Shipment | null;
  // The hub chosen on the page, filled in for a new truck.
  defaultHubId?: string;
  onClose: () => void;
}

/** Creates a truck run for a hub, or changes its truck and driver while it is loading. */
export function ShipmentFormModal({ cycleId, hubs, shipment, defaultHubId, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<ShipmentFormValues>();
  const create = api.useMutation("post", "/admin/shipments");
  const update = api.useMutation("put", "/admin/shipments/{shipmentId}");

  async function save(values: ShipmentFormValues) {
    const truck = {
      vehicleNumber: values.vehicleNumber,
      truckDriverName: values.truckDriverName,
      truckDriverPhone: values.truckDriverPhone,
    };

    try {
      if (shipment === null) {
        await create.mutateAsync({ body: { cycleId, hubId: values.hubId, ...truck } });
      } else {
        await update.mutateAsync({ params: { path: { shipmentId: shipment.id } }, body: truck });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success(shipment === null ? "Truck added" : "Truck saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/shipments"] });
    onClose();
  }

  const initialValues: Partial<ShipmentFormValues> =
    shipment === null
      ? { hubId: defaultHubId }
      : {
          hubId: shipment.hubId,
          vehicleNumber: shipment.vehicleNumber,
          truckDriverName: shipment.truckDriverName,
          truckDriverPhone: shipment.truckDriverPhone,
        };

  return (
    <Modal
      open
      title={shipment === null ? "New truck" : "Edit truck"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={create.isPending || update.isPending}
      destroyOnHidden
    >
      <Form<ShipmentFormValues> form={form} layout="vertical" initialValues={initialValues} onFinish={save}>
        <Form.Item name="hubId" label="From hub" rules={[{ required: true, message: "Choose the hub" }]}>
          <Select
            disabled={shipment !== null}
            placeholder="Choose the hub"
            options={hubs.filter((hub) => hub.isActive).map((hub) => ({ value: hub.id, label: hub.name }))}
          />
        </Form.Item>
        <Form.Item name="vehicleNumber" label="Number plate" rules={[{ required: true, min: 2, max: 50 }]}>
          <Input placeholder="Dhaka Metro-Ta 11-2233" />
        </Form.Item>
        <Form.Item name="truckDriverName" label="Truck driver" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input placeholder="Name" />
        </Form.Item>
        <Form.Item name="truckDriverPhone" label="Truck driver's phone" rules={[{ required: true, min: 5, max: 20 }]}>
          <Input placeholder="01711000000" inputMode="tel" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
