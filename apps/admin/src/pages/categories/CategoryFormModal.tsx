import type { Schema } from "@fosolhat/api-client";
import { App, Form, Input, InputNumber, Modal } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";

type Category = Schema<"CategoryDto">;
type SaveCategoryRequest = Schema<"SaveCategoryRequest">;

interface Props {
  /** null = create a new category. */
  category: Category | null;
  onClose: () => void;
}

export function CategoryFormModal({ category, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<SaveCategoryRequest>();

  const createCategory = api.useMutation("post", "/admin/categories");
  const updateCategory = api.useMutation("put", "/admin/categories/{categoryId}");

  async function save(values: SaveCategoryRequest) {
    try {
      if (category === null) {
        await createCategory.mutateAsync({ body: values });
      } else {
        await updateCategory.mutateAsync({ params: { path: { categoryId: category.id } }, body: values });
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Category saved");
    // Reload every list that shows categories.
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/categories"] });
    onClose();
  }

  return (
    <Modal
      open
      title={category === null ? "New category" : "Edit category"}
      okText="Save"
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={createCategory.isPending || updateCategory.isPending}
      destroyOnHidden
    >
      <Form<SaveCategoryRequest>
        form={form}
        layout="vertical"
        initialValues={category ?? { nameEn: "", nameBn: "", sortOrder: 0 }}
        onFinish={save}
      >
        <Form.Item name="nameEn" label="Name (English)" rules={[{ required: true, max: 100 }]}>
          <Input autoFocus />
        </Form.Item>
        <Form.Item name="nameBn" label="Name (Bangla)" rules={[{ required: true, max: 100 }]}>
          <Input />
        </Form.Item>
        <Form.Item name="sortOrder" label="Order (lower numbers first)" rules={[{ required: true }]}>
          <InputNumber min={0} max={10000} precision={0} />
        </Form.Item>
      </Form>
    </Modal>
  );
}