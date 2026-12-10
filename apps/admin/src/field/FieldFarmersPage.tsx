import { PlusOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Card, Empty, Flex, Input, Spin, Tag, Typography } from "antd";
import { useState } from "react";
import { api } from "../api";
import { getErrorMessage } from "../common/errors";
import { FarmerCropsModal } from "../common/FarmerCropsModal";
import { colors } from "../theme";
import { FieldFarmerFormModal } from "./FieldFarmerFormModal";

type Farmer = Schema<"FarmerDto">;

// The farmer form: closed, registering a new farmer, or editing one.
type ModalState = { mode: "closed" } | { mode: "open"; farmer: Farmer | null };

/** The hub's farmers: search, register a new farmer, or fix a farmer's details. */
export function FieldFarmersPage() {
  const [search, setSearch] = useState("");
  const [modal, setModal] = useState<ModalState>({ mode: "closed" });
  const [cropsOf, setCropsOf] = useState<Farmer | null>(null);

  const trimmedSearch = search.trim();
  const farmers = api.useQuery("get", "/field/farmers", {
    params: { query: { search: trimmedSearch === "" ? undefined : trimmedSearch } },
  });

  return (
    <>
      <Flex gap={8} style={{ marginBottom: 16 }}>
        <Input.Search
          size="large"
          allowClear
          placeholder="Name, village or phone"
          onSearch={(value) => setSearch(value)}
        />
        <Button type="primary" size="large" icon={<PlusOutlined />} onClick={() => setModal({ mode: "open", farmer: null })}>
          Register
        </Button>
      </Flex>

      {farmers.error && <Alert type="error" title={getErrorMessage(farmers.error)} style={{ marginBottom: 16 }} />}

      <Card styles={{ body: { padding: 0 } }}>
        {farmers.isLoading && <Spin style={{ display: "block", margin: 24 }} />}
        {farmers.data?.length === 0 && <Empty description="No farmers found." style={{ padding: 24 }} />}
        {farmers.data?.map((farmer, index) => (
          <Flex
            key={farmer.id}
            justify="space-between"
            align="center"
            gap={12}
            style={{ padding: 16, borderTop: index > 0 ? `1px solid ${colors.borderLight}` : undefined }}
          >
            <div>
              <div style={{ fontWeight: 600, fontSize: 16 }}>
                {farmer.name} {!farmer.isActive && <Tag>No longer supplies</Tag>}
              </div>
              <Typography.Text type="secondary">
                {farmer.village} · {farmer.phoneNumber}
                {farmer.bkashNumber && ` · bKash ${farmer.bkashNumber}`}
              </Typography.Text>
              <div>
                <Typography.Text type="secondary">
                  Grows: {farmer.crops.length === 0 ? "not recorded" : farmer.crops.map((crop) => crop.productNameEn).join(", ")}
                </Typography.Text>
              </div>
            </div>
            <Flex vertical gap={8}>
              <Button onClick={() => setModal({ mode: "open", farmer })}>Edit</Button>
              <Button onClick={() => setCropsOf(farmer)}>Crops</Button>
            </Flex>
          </Flex>
        ))}
      </Card>

      {modal.mode === "open" && <FieldFarmerFormModal farmer={modal.farmer} onClose={() => setModal({ mode: "closed" })} />}
      {cropsOf !== null && <FarmerCropsModal farmer={cropsOf} source="field" onClose={() => setCropsOf(null)} />}
    </>
  );
}
