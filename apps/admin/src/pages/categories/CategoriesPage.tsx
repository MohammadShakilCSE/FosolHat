import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Table } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { PageHeader } from "../../layout/PageHeader";
import { CategoryFormModal } from "./CategoryFormModal";

type Category = Schema<"CategoryDto">;

/** Product categories, in the order buyers see them. */
export function CategoriesPage() {
  const categories = api.useQuery("get", "/admin/categories");

  // undefined = dialog closed, null = creating a new category, a category = editing it.
  const [editing, setEditing] = useState<Category | null | undefined>(undefined);

  return (
    <>
      <PageHeader
        title="Categories"
        description="Groups of products, shown to buyers in this order."
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing(null)}>
            New category
          </Button>
        }
      />

      {categories.error && <Alert type="error" title={getErrorMessage(categories.error)} style={{ marginBottom: 16 }} />}

      <Table<Category>
        rowKey="id"
        loading={categories.isLoading}
        dataSource={categories.data}
        pagination={false}
        columns={[
          { title: "Order", dataIndex: "sortOrder", width: 80 },
          { title: "Name (English)", dataIndex: "nameEn" },
          { title: "Name (Bangla)", dataIndex: "nameBn" },
          {
            title: "",
            width: 100,
            render: (_, category) => (
              <Button size="small" onClick={() => setEditing(category)}>
                Edit
              </Button>
            ),
          },
        ]}
      />

      {editing !== undefined && <CategoryFormModal category={editing} onClose={() => setEditing(undefined)} />}
    </>
  );
}