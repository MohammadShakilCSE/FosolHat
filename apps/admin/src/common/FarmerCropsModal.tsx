import type { Schema } from "@fosolhat/api-client";
import { DeleteOutlined } from "@ant-design/icons";
import { App, Button, Empty, Flex, Form, InputNumber, Modal, Select, Typography } from "antd";
import { useState } from "react";
import { api, fetchClient, queryClient } from "../api";
import { colors } from "../theme";
import { getErrorMessage } from "./errors";

type Farmer = Schema<"FarmerDto">;
type CropProduct = Schema<"CropProductDto">;

interface CropFormValues {
  productId: string;
  weeklyQuantity?: number | null;
}

interface Props {
  farmer: Farmer;
  /** "admin" for ops (any farmer), "field" for hub agents (their hub's farmers). */
  source: "admin" | "field";
  onClose: () => void;
}

/**
 * What a farmer grows, and how much they can usually bring in a week. Ops use it to get allocation suggestions.
 * Choosing a product the farmer already grows changes its weekly quantity.
 */
export function FarmerCropsModal({ farmer: initialFarmer, source, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<CropFormValues>();
  // The API answers every change with the farmer, so the list here is always what was saved.
  const [farmer, setFarmer] = useState(initialFarmer);
  const [saving, setSaving] = useState(false);

  const products = api.useQuery("get", source === "admin" ? "/admin/farmers/crop-products" : "/field/farmers/crop-products");
  const chosenProductId = Form.useWatch("productId", form);
  const chosenProduct = products.data?.find((p) => p.productId === chosenProductId);
  const alreadyGrown = farmer.crops.some((c) => c.productId === chosenProductId);

  async function afterChange(updated: Farmer | undefined, error: unknown) {
    if (updated === undefined) {
      message.error(getErrorMessage(error));
      return false;
    }

    setFarmer(updated);
    await queryClient.invalidateQueries({ queryKey: ["get", source === "admin" ? "/admin/farmers" : "/field/farmers"] });
    return true;
  }

  async function save(values: CropFormValues) {
    const options = {
      params: { path: { farmerId: farmer.id, productId: values.productId } },
      body: { weeklyQuantity: values.weeklyQuantity ?? null },
    };

    setSaving(true);
    try {
      const { data, error } =
        source === "admin"
          ? await fetchClient.PUT("/admin/farmers/{farmerId}/crops/{productId}", options)
          : await fetchClient.PUT("/field/farmers/{farmerId}/crops/{productId}", options);
      if (await afterChange(data, error)) {
        form.resetFields();
      }
    } catch (error) {
      message.error(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  }

  async function remove(productId: string) {
    const options = { params: { path: { farmerId: farmer.id, productId } } };
    try {
      const { data, error } =
        source === "admin"
          ? await fetchClient.DELETE("/admin/farmers/{farmerId}/crops/{productId}", options)
          : await fetchClient.DELETE("/field/farmers/{farmerId}/crops/{productId}", options);
      await afterChange(data, error);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
  }

  function productLabel(product: CropProduct): string {
    return `${product.nameEn} · ${product.nameBn}`;
  }

  return (
    <Modal open title={`Crops of ${farmer.name}`} footer={null} onCancel={onClose} destroyOnHidden>
      {farmer.crops.length === 0 ? (
        <Empty description="No crops yet." image={Empty.PRESENTED_IMAGE_SIMPLE} />
      ) : (
        <div className="farmer-crops">
          {farmer.crops.map((crop) => (
            <Flex
              key={crop.productId}
              className="farmer-crop"
              justify="space-between"
              align="center"
              style={{ padding: "8px 0", borderBottom: `1px solid ${colors.borderLight}` }}
            >
              <div>
                <div style={{ fontWeight: 600 }}>{`${crop.productNameEn} · ${crop.productNameBn}`}</div>
                <Typography.Text type="secondary">
                  {crop.weeklyQuantity === null ? "Weekly amount not known" : `About ${crop.weeklyQuantity} ${crop.unit} a week`}
                </Typography.Text>
              </div>
              <Button
                danger
                type="text"
                icon={<DeleteOutlined />}
                aria-label={`Remove ${crop.productNameEn}`}
                onClick={() => void remove(crop.productId)}
              />
            </Flex>
          ))}
        </div>
      )}

      <Typography.Title level={5} style={{ marginTop: 16 }}>
        Add or change a crop
      </Typography.Title>
      <Form<CropFormValues> form={form} layout="vertical" onFinish={save}>
        <Form.Item name="productId" label="Product" rules={[{ required: true, message: "Choose a product" }]}>
          <Select
            showSearch={{ optionFilterProp: "label" }}
            loading={products.isLoading}
            placeholder="Search products"
            options={products.data?.map((product) => ({ value: product.productId, label: productLabel(product) }))}
          />
        </Form.Item>
        <Form.Item
          name="weeklyQuantity"
          label={`Usually brings a week${chosenProduct ? ` (${chosenProduct.unit})` : ""}`}
          extra="Leave empty if you don't know."
        >
          <InputNumber
            min={0.001}
            max={100000}
            precision={chosenProduct !== undefined && chosenProduct.unit !== "Kg" ? 0 : undefined}
            inputMode="decimal"
            style={{ width: "100%" }}
          />
        </Form.Item>
        <Flex justify="flex-end">
          <Button type="primary" htmlType="submit" loading={saving}>
            {alreadyGrown ? "Change crop" : "Add crop"}
          </Button>
        </Flex>
      </Form>
    </Modal>
  );
}
