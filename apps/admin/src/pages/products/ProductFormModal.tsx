import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, Modal, Select } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { productUnits } from "../../common/format";

type Product = Schema<"ProductDto">;
type Category = Schema<"CategoryDto">;
type SaveProductRequest = Schema<"SaveProductRequest">;

interface Props {
  /** null = create a new product. */
  product: Product | null;
  categories: Category[];
  onClose: () => void;
}

export function ProductFormModal({ product, categories, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SaveProductRequest>();

  const createProduct = api.useMutation("post", "/admin/products");
  const updateProduct = api.useMutation("put", "/admin/products/{productId}");

  async function save(values: SaveProductRequest) {
    try {
      if (product === null) {
        await createProduct.mutateAsync({ body: values });
      } else {
        await updateProduct.mutateAsync({ params: { path: { productId: product.id } }, body: values });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Product saved");
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/products"] });
    onClose();
  }

  return (
    <Modal
      open
      title={product === null ? "New product" : "Edit product"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createProduct.isPending || updateProduct.isPending}
      destroyOnHidden
    >
      <Form<SaveProductRequest>
        form={form}
        layout="vertical"
        initialValues={product ?? { nameEn: "", nameBn: "", unit: "Kg" }}
        onFinish={save}
      >
        <Form.Item name="nameEn" label="Name (English)" rules={[{ required: true, max: 150 }]}>
          <Input autoFocus />
        </Form.Item>
        <Form.Item name="nameBn" label="Name (Bangla)" rules={[{ required: true, max: 150 }]}>
          <Input />
        </Form.Item>
        <Form.Item name="categoryId" label="Category" rules={[{ required: true }]}>
          <Select options={categories.map((c) => ({ value: c.id, label: c.nameEn }))} />
        </Form.Item>
        <Form.Item name="unit" label="Sold by" rules={[{ required: true }]}>
          <Select options={productUnits.map((unit) => ({ value: unit, label: unit }))} />
        </Form.Item>
      </Form>
    </Modal>
  );
}