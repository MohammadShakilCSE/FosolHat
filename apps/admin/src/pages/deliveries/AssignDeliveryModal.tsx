import type { Schema } from "@fosolhat/api-client";
import { App, Form, Modal, Select, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Delivery = Schema<"DeliveryDto">;
type Hub = Schema<"HubDto">;

interface AssignFormValues {
  hubId?: string;
  driverUserId?: string;
}

interface Props {
  delivery: Delivery;
  hubs: Hub[];
  onClose: () => void;
}

/** Chooses the hub that packs a delivery and the driver who takes it. The hub can't change once packing is done. */
export function AssignDeliveryModal({ delivery, hubs, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<AssignFormValues>();
  const drivers = api.useQuery("get", "/admin/deliveries/drivers");
  const assign = api.useMutation("put", "/admin/deliveries/{deliveryId}/assignment");

  async function save(values: AssignFormValues) {
    try {
      await assign.mutateAsync({
        params: { path: { deliveryId: delivery.id } },
        // An empty select means "not chosen": the API wants null.
        body: { hubId: values.hubId ?? null, driverUserId: values.driverUserId ?? null },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Delivery assigned");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/deliveries"] });
    onClose();
  }

  // Closed hubs can't pack, but the hub already chosen stays in the list.
  const hubOptions = hubs
    .filter((hub) => hub.isActive || hub.id === delivery.hubId)
    .map((hub) => ({ value: hub.id, label: hub.name }));

  return (
    <Modal
      open
      title="Assign delivery"
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={assign.isPending}
      destroyOnHidden
    >
      <Typography.Paragraph>
        <strong>{delivery.organizationName}</strong> · {delivery.area}
      </Typography.Paragraph>
      <Form<AssignFormValues>
        form={form}
        layout="vertical"
        initialValues={{ hubId: delivery.hubId ?? undefined, driverUserId: delivery.driverUserId ?? undefined }}
        onFinish={save}
      >
        <Form.Item
          name="hubId"
          label="Packing hub"
          extra={delivery.status === "Packed" ? "Already packed: the hub can't change." : undefined}
        >
          <Select allowClear placeholder="Not chosen" options={hubOptions} disabled={delivery.status === "Packed"} />
        </Form.Item>
        <Form.Item
          name="driverUserId"
          label="Driver"
          extra="Users with the Driver role. Give someone the role on the Users page."
        >
          <Select
            allowClear
            // Type part of the phone number to find a driver quickly.
            showSearch={{ optionFilterProp: "label" }}
            placeholder="Not chosen"
            loading={drivers.isLoading}
            options={drivers.data?.map((driver) => ({ value: driver.userId, label: driver.phoneNumber }))}
          />
        </Form.Item>
      </Form>
    </Modal>
  );
}
