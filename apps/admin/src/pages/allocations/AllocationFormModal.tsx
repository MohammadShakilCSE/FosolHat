import type { Schema } from "@fosolhat/api-client";
import { App, Form, InputNumber, Modal, Select, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Allocation = Schema<"AllocationDto">;
type Hub = Schema<"HubDto">;

interface AllocationFormValues {
  farmerId: string;
  productId: string;
  quantity: number;
}

interface Props {
  cycleId: string;
  /** The allocation to change, or null to plan a new one. */
  allocation: Allocation | null;
  /** The hub chosen in the page's filter, used to narrow the farmer list. */
  defaultHubId: string | undefined;
  hubs: Hub[];
  onClose: () => void;
}

/**
 * Plans an allocation (farmer + product + quantity) for the cycle, or changes the quantity of one.
 * The farmer's price is copied from the cycle's price list when it is planned.
 */
export function AllocationFormModal({ cycleId, allocation, defaultHubId, hubs, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<AllocationFormValues>();
  const [hubId, setHubId] = useState<string | undefined>(defaultHubId);

  const farmers = api.useQuery("get", "/admin/farmers", { params: { query: { hubId } } }, { enabled: allocation === null });
  // Only products on this cycle's published price list have a farmer price.
  const catalog = api.useQuery("get", "/catalog", { params: { query: { cycleId } } }, { enabled: allocation === null });

  const createAllocation = api.useMutation("post", "/admin/allocations");
  const changeAllocation = api.useMutation("put", "/admin/allocations/{allocationId}");

  async function save(values: AllocationFormValues) {
    try {
      if (allocation === null) {
        await createAllocation.mutateAsync({ body: { cycleId, ...values } });
      } else {
        await changeAllocation.mutateAsync({
          params: { path: { allocationId: allocation.id } },
          body: { quantity: values.quantity },
        });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Allocation saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/allocations"] });
    onClose();
  }

  const productOptions = (catalog.data ?? []).flatMap((category) =>
    category.products.map((product) => ({
      value: product.id,
      label: `${product.nameEn} · ${product.nameBn} (${product.unit})`,
    })),
  );

  return (
    <Modal
      open
      title={allocation === null ? "Plan allocation" : "Change allocation"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createAllocation.isPending || changeAllocation.isPending}
      destroyOnHidden
    >
      <Form<AllocationFormValues>
        form={form}
        layout="vertical"
        initialValues={allocation === null ? {} : { quantity: allocation.quantity }}
        onFinish={save}
      >
        {allocation === null ? (
          <>
            <Form.Item label="Hub">
              <Select
                placeholder="All hubs"
                allowClear
                value={hubId}
                onChange={(value: string | undefined) => {
                  setHubId(value);
                  form.setFieldValue("farmerId", undefined);
                }}
                options={hubs.filter((hub) => hub.isActive).map((hub) => ({ value: hub.id, label: hub.name }))}
              />
            </Form.Item>
            <Form.Item name="farmerId" label="Farmer" rules={[{ required: true, message: "Choose a farmer" }]}>
              <Select
                showSearch={{ optionFilterProp: "label" }}
                placeholder="Choose a farmer"
                loading={farmers.isLoading}
                options={farmers.data?.map((farmer) => ({
                  value: farmer.id,
                  label: `${farmer.name} · ${farmer.village} · ${farmer.hubName ?? ""}`,
                }))}
              />
            </Form.Item>
            <Form.Item
              name="productId"
              label="Product"
              rules={[{ required: true, message: "Choose a product" }]}
              extra={
                !catalog.isLoading && productOptions.length === 0
                  ? "No published price list for this cycle yet: publish one first."
                  : undefined
              }
            >
              <Select
                showSearch={{ optionFilterProp: "label" }}
                placeholder="Choose a product"
                loading={catalog.isLoading}
                options={productOptions}
              />
            </Form.Item>
          </>
        ) : (
          <Typography.Paragraph>
            {allocation.farmerName} · {allocation.productNameEn} ({allocation.unit})
          </Typography.Paragraph>
        )}
        <Form.Item
          name="quantity"
          label="Quantity"
          extra="How much the farmer is asked to bring."
          rules={[{ required: true, message: "Enter a quantity" }]}
        >
          <InputNumber min={0.001} max={100000} style={{ width: "100%" }} autoFocus={allocation !== null} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
