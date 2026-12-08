import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Flex, Select, Space, Switch, Table, Tag, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { ProductFormModal } from "./ProductFormModal";

type Product = Schema<"ProductDto">;

/** Every product the business sells. Products are deactivated, never deleted. */
export function ProductsPage() {
  const { message } = App.useApp();
  const [categoryId, setCategoryId] = useState<string | undefined>(undefined);
  const [includeInactive, setIncludeInactive] = useState(false);
  const [editing, setEditing] = useState<Product | null | undefined>(undefined);

  const categories = api.useQuery("get", "/admin/categories");
  const products = api.useQuery("get", "/admin/products", {
    params: { query: { categoryId, includeInactive } },
  });

  const deactivate = api.useMutation("post", "/admin/products/{productId}/deactivate");
  const activate = api.useMutation("post", "/admin/products/{productId}/activate");

  function categoryName(id: string): string {
    const category = categories.data?.find((c) => c.id === id);
    return category ? category.nameEn : "";
  }

  async function setActive(product: Product, active: boolean) {
    const request = { params: { path: { productId: product.id } } };
    try {
      if (active) {
        await activate.mutateAsync(request);
      } else {
        await deactivate.mutateAsync(request);
      }
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/products"] });
  }

  return (
    <>
      <Flex justify="space-between" align="center">
        <Typography.Title level={3}>Products</Typography.Title>
        <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing(null)}>
          New product
        </Button>
      </Flex>

      <Space style={{ marginBottom: 16 }} wrap>
        <Select
          placeholder="All categories"
          allowClear
          style={{ width: 220 }}
          value={categoryId}
          onChange={setCategoryId}
          options={categories.data?.map((c) => ({ value: c.id, label: c.nameEn }))}
        />
        <Space>
          <Switch checked={includeInactive} onChange={setIncludeInactive} />
          Show inactive
        </Space>
      </Space>

      {products.error && <Alert type="error" title={getErrorMessage(products.error)} style={{ marginBottom: 16 }} />}

      <Table<Product>
        rowKey="id"
        loading={products.isLoading}
        dataSource={products.data}
        pagination={{ pageSize: 50, hideOnSinglePage: true }}
        columns={[
          { title: "Name (English)", dataIndex: "nameEn" },
          { title: "Name (Bangla)", dataIndex: "nameBn" },
          { title: "Category", render: (_, product) => categoryName(product.categoryId) },
          { title: "Unit", dataIndex: "unit", width: 90 },
          {
            title: "Status",
            width: 100,
            render: (_, product) => (product.isActive ? <Tag color="green">Active</Tag> : <Tag>Inactive</Tag>),
          },
          {
            title: "",
            width: 190,
            render: (_, product) => (
              <Space>
                <Button size="small" onClick={() => setEditing(product)}>
                  Edit
                </Button>
                <Button size="small" onClick={() => setActive(product, !product.isActive)}>
                  {product.isActive ? "Deactivate" : "Activate"}
                </Button>
              </Space>
            ),
          },
        ]}
      />

      {editing !== undefined && (
        <ProductFormModal product={editing} categories={categories.data ?? []} onClose={() => setEditing(undefined)} />
      )}
    </>
  );
}