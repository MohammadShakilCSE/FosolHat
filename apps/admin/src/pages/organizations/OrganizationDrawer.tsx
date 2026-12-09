import type { Schema } from "@fosolhat/api-client";
import { Alert, App, Button, Descriptions, Drawer, Segmented, Spin, Table, Typography } from "antd";
import { useState } from "react";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, markets } from "../../common/format";
import { OrganizationFormModal } from "./OrganizationFormModal";

type Market = Schema<"Market">;
type Member = Schema<"OrganizationMemberDto">;

interface Props {
  organizationId: string;
  onClose: () => void;
}

/** One organization: its details, its members, and the market whose prices it orders at. */
export function OrganizationDrawer({ organizationId, onClose }: Props) {
  const { message } = App.useApp();
  const [editing, setEditing] = useState(false);

  const organization = api.useQuery("get", "/admin/organizations/{organizationId}", {
    params: { path: { organizationId } },
  });
  const changeMarket = api.useMutation("put", "/admin/organizations/{organizationId}/market");

  async function setMarket(market: Market) {
    try {
      await changeMarket.mutateAsync({ params: { path: { organizationId } }, body: { market } });
      message.success(`Now ordering at ${market} prices. An order already started this week keeps its prices.`);
    } catch (error) {
      message.error(getErrorMessage(error));
    }
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/organizations"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/organizations/{organizationId}"] });
  }

  const data = organization.data;

  return (
    <Drawer
      open
      size="large"
      title={data?.name ?? "Organization"}
      onClose={onClose}
      extra={data && <Button onClick={() => setEditing(true)}>Edit details</Button>}
    >
      {organization.isLoading && <Spin />}
      {organization.error && <Alert type="error" title={getErrorMessage(organization.error)} />}

      {data && (
        <>
          <Descriptions column={1} bordered size="small" style={{ marginBottom: 24 }}>
            <Descriptions.Item label="Type">{data.type}</Descriptions.Item>
            <Descriptions.Item label="Contact phone">{data.contactPhone}</Descriptions.Item>
            <Descriptions.Item label="Delivery address">{data.deliveryAddress}</Descriptions.Item>
            <Descriptions.Item label="Area">{data.area}</Descriptions.Item>
            <Descriptions.Item label="Created">{formatDateTime(data.createdAt)}</Descriptions.Item>
          </Descriptions>

          <Typography.Title level={5}>Market</Typography.Title>
          <Typography.Paragraph type="secondary">
            Whose prices this organization orders at. Buyers near a village hub get HubLocal prices.
          </Typography.Paragraph>
          <Segmented<Market>
            options={markets}
            value={data.market}
            disabled={changeMarket.isPending}
            onChange={setMarket}
            style={{ marginBottom: 24 }}
          />

          <Typography.Title level={5}>Members</Typography.Title>
          <Table<Member>
            rowKey="userId"
            size="small"
            pagination={false}
            dataSource={data.members}
            columns={[
              { title: "Phone", dataIndex: "phoneNumber" },
              { title: "Role", dataIndex: "role" },
              { title: "Added", render: (_, member) => formatDateTime(member.addedAt) },
            ]}
          />
        </>
      )}

      {editing && data && <OrganizationFormModal organization={data} onClose={() => setEditing(false)} />}
    </Drawer>
  );
}
