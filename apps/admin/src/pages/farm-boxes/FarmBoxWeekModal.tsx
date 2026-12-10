import { DeleteOutlined, PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Flex, Form, InputNumber, Modal, Popconfirm, Select, Spin, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { cycleStatusColors } from "../cycles/cycleStatus";
import { cycleLabel, isAcceptingOrders } from "../price-lists/cycleLabel";

type FarmBox = Schema<"FarmBoxDto">;
type FarmBoxWeek = Schema<"FarmBoxWeekDto">;

interface ItemValues {
  productId: string;
  quantity: number;
}

interface WeekFormValues {
  items: ItemValues[];
}

interface Props {
  farmBox: FarmBox;
  onClose: () => void;
}

/**
 * What goes in a farm box for one cycle. Ops fill in the contents, then "send" them: the order job then
 * creates a draft order for every subscriber, and the contents can no longer change.
 */
export function FarmBoxWeekModal({ farmBox, onClose }: Props) {
  const cycles = api.useQuery("get", "/admin/cycles");
  const currentCycles = api.useQuery("get", "/cycles/current");
  const [chosenCycleId, setChosenCycleId] = useState<string | undefined>(undefined);
  // When the modal opened; good enough to tell whether a cycle still takes orders (the API checks too).
  const [openedAt] = useState(() => Date.now());

  // Until ops pick one: the cycle taking orders with the earliest cut-off, else the newest cycle.
  const cycleId = chosenCycleId ?? currentCycles.data?.[0]?.id ?? cycles.data?.[0]?.id;
  const cycle = cycles.data?.find((c) => c.id === cycleId);

  const week = api.useQuery(
    "get",
    "/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}",
    { params: { path: { farmBoxId: farmBox.id, cycleId: cycleId ?? "" } } },
    { enabled: cycleId !== undefined },
  );

  return (
    <Modal open title={`Contents · ${farmBox.nameEn}`} footer={null} onCancel={onClose} width={720} destroyOnHidden>
      <Flex vertical gap={16}>
        <Select
          style={{ width: "100%" }}
          placeholder="Choose a cycle"
          loading={cycles.isLoading}
          value={cycle?.id}
          onChange={setChosenCycleId}
          options={cycles.data?.map((c) => ({
            value: c.id,
            label: (
              <Flex justify="space-between" align="center" gap={8}>
                <span>{cycleLabel(c)}</span>
                <Tag color={cycleStatusColors[c.status]} style={{ marginInlineEnd: 0 }}>
                  {c.status}
                </Tag>
              </Flex>
            ),
          }))}
        />

        {week.error && <Alert type="error" title={getErrorMessage(week.error)} />}
        {week.isLoading && <Spin />}

        {/* The key makes the form start again from the saved contents when another cycle is chosen. */}
        {week.data !== undefined && cycle !== undefined && (
          <WeekForm
            key={cycle.id}
            farmBox={farmBox}
            week={week.data}
            canChange={isAcceptingOrders(cycle, openedAt)}
          />
        )}
      </Flex>
    </Modal>
  );
}

interface WeekFormProps {
  farmBox: FarmBox;
  week: FarmBoxWeek;
  /** False once the cycle stops taking orders: the API refuses changes then. */
  canChange: boolean;
}

function WeekForm({ farmBox, week, canChange }: WeekFormProps) {
  const { message } = App.useApp();
  const [form] = Form.useForm<WeekFormValues>();
  const saveWeek = api.useMutation("put", "/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}");
  const sendWeek = api.useMutation("post", "/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}/send");

  // Products on this cycle's Dhaka price list, the list buyers see on the website.
  const catalog = api.useQuery("get", "/catalog", { params: { query: { cycleId: week.cycleId } } });
  const productOptions = (catalog.data ?? []).flatMap((category) =>
    category.products.map((product) => ({
      value: product.id,
      label: `${product.nameEn} · ${product.nameBn} (${product.unit})`,
    })),
  );

  const path = { farmBoxId: farmBox.id, cycleId: week.cycleId };
  const readOnly = week.isSent || !canChange;

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/farm-boxes/{farmBoxId}/weeks/{cycleId}"] });
  }

  /** Saves the form; returns false (and shows why) when the API refuses. */
  async function save(): Promise<boolean> {
    let values: WeekFormValues;
    try {
      values = await form.validateFields();
    } catch {
      return false;
    }

    try {
      await saveWeek.mutateAsync({ params: { path }, body: { items: values.items ?? [] } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return false;
    }
    return true;
  }

  async function saveOnly() {
    if (await save()) {
      message.success("Contents saved");
      await refresh();
    }
  }

  // Sending uses what is saved, so unsaved changes in the form are saved first.
  async function saveAndSend() {
    if (!(await save())) {
      return;
    }
    try {
      await sendWeek.mutateAsync({ params: { path } });
    } catch (error) {
      message.error(getErrorMessage(error));
      await refresh();
      return;
    }
    message.success("Sent: subscribers get a draft order within a few minutes");
    await refresh();
  }

  const initialValues: WeekFormValues = {
    items: week.items.map((item) => ({ productId: item.productId, quantity: item.quantity })),
  };

  return (
    <Flex vertical gap={12}>
      {week.isSent && (
        <Alert
          type="success"
          title={`Sent to subscribers ${formatDateTime(week.sentAt)}. The contents can no longer change.`}
        />
      )}
      {!week.isSent && !canChange && (
        <Alert type="info" title="This cycle no longer takes orders, so its contents can't change." />
      )}

      <Form<WeekFormValues> form={form} initialValues={initialValues} disabled={readOnly}>
        <Form.List name="items">
          {(fields, { add, remove }) => (
            <Flex vertical gap={8}>
              {fields.length === 0 && <Typography.Text type="secondary">No products in this box yet.</Typography.Text>}
              {fields.map((field) => (
                <Flex key={field.key} gap={8} align="start">
                  <Form.Item
                    name={[field.name, "productId"]}
                    rules={[{ required: true, message: "Choose a product" }]}
                    style={{ flex: 1, marginBottom: 0 }}
                  >
                    <Select
                      placeholder="Product"
                      loading={catalog.isLoading}
                      options={productOptions}
                      showSearch={{ optionFilterProp: "label" }}
                    />
                  </Form.Item>
                  <Form.Item
                    name={[field.name, "quantity"]}
                    rules={[{ required: true, message: "Quantity" }]}
                    style={{ marginBottom: 0 }}
                  >
                    <InputNumber min={0.001} max={10000} placeholder="Qty" style={{ width: 110 }} />
                  </Form.Item>
                  <Button icon={<DeleteOutlined />} aria-label="Remove product" onClick={() => remove(field.name)} />
                </Flex>
              ))}
              {!readOnly && (
                <Button type="dashed" icon={<PlusOutlined />} onClick={() => add()} style={{ alignSelf: "start" }}>
                  Add product
                </Button>
              )}
            </Flex>
          )}
        </Form.List>
      </Form>

      {week.items.length > 0 && (
        <Typography.Text>
          Saved contents cost about <strong>{formatTaka(week.estimatedTotal)}</strong> at Dhaka prices (target{" "}
          {formatTaka(farmBox.approxPrice)}).
        </Typography.Text>
      )}

      {!readOnly && (
        <Flex gap={8} justify="end">
          <Button onClick={saveOnly} loading={saveWeek.isPending && !sendWeek.isPending}>
            Save
          </Button>
          <Popconfirm
            title="Send to subscribers?"
            description="Every subscriber gets a draft order with these products. The contents can't change afterwards."
            okText="Send"
            onConfirm={saveAndSend}
            disabled={!farmBox.isActive}
          >
            <Button type="primary" disabled={!farmBox.isActive} loading={sendWeek.isPending}>
              Send to subscribers
            </Button>
          </Popconfirm>
        </Flex>
      )}
      {!readOnly && !farmBox.isActive && (
        <Typography.Text type="secondary">Activate the box before sending its contents.</Typography.Text>
      )}
    </Flex>
  );
}
