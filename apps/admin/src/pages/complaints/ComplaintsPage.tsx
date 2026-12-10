import { CheckCircleOutlined, NodeIndexOutlined, PictureOutlined } from "@ant-design/icons";
import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Card, Modal, Segmented, Space, Table, Tag, Typography, type TableColumnsType } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime, formatTaka } from "../../common/format";
import { PageHeader } from "../../layout/PageHeader";
import { DeliverySources } from "../deliveries/DeliverySources";
import { ComplaintPhotoModal } from "./ComplaintPhotoModal";
import { complaintReasonLabels, complaintStatusColors, complaintStatuses } from "./complaintLabels";
import { ResolveComplaintModal } from "./ResolveComplaintModal";

type Complaint = Schema<"ComplaintDto">;
type ComplaintStatus = Schema<"ComplaintStatus">;

/**
 * Buyers' complaints about delivered products (reported within 24 hours of delivery). Look at the photo, then credit
 * money back to the buyer's wallet or reject with a note. Open complaints are listed oldest first.
 */
export function ComplaintsPage() {
  const [status, setStatus] = useState<ComplaintStatus>("Open");
  const [photoFor, setPhotoFor] = useState<string | null>(null);
  const [resolving, setResolving] = useState<Complaint | null>(null);
  // The complaint whose product is traced back to the farmers ("Source").
  const [sourceFor, setSourceFor] = useState<Complaint | null>(null);

  const complaints = api.useQuery("get", "/admin/complaints", { params: { query: { status } } });

  const columns: TableColumnsType<Complaint> = [
    { title: "Reported", width: 170, render: (_, row) => formatDateTime(row.createdAt) },
    {
      title: "Buyer",
      render: (_, row) => <strong>{row.organizationName ?? "Unknown buyer"}</strong>,
    },
    {
      title: "Product",
      render: (_, row) => (
        <div>
          <div>
            {row.productNameEn} · {row.quantity} {row.unit}
          </div>
          <Typography.Text type="secondary">{complaintReasonLabels[row.reason]}</Typography.Text>
        </div>
      ),
    },
    { title: "Claimed", align: "right", render: (_, row) => formatTaka(row.claimedAmount) },
    {
      title: "Status",
      render: (_, row) => (
        <div>
          <Tag color={complaintStatusColors[row.status]}>{row.status}</Tag>
          {row.creditAmount !== null && <Typography.Text>{formatTaka(row.creditAmount)}</Typography.Text>}
        </div>
      ),
    },
    {
      title: "",
      align: "right",
      render: (_, row) => (
        <Space>
          <Button icon={<NodeIndexOutlined />} onClick={() => setSourceFor(row)}>
            Source
          </Button>
          {row.hasPhoto && (
            <Button icon={<PictureOutlined />} onClick={() => setPhotoFor(row.id)}>
              Photo
            </Button>
          )}
          {row.status === "Open" && (
            <Button type="primary" icon={<CheckCircleOutlined />} onClick={() => setResolving(row)}>
              Resolve
            </Button>
          )}
        </Space>
      ),
    },
  ];

  return (
    <>
      <PageHeader
        title="Complaints"
        description="Problems buyers reported within 24 hours of delivery. A credit goes back to the buyer's wallet."
      />

      <Segmented<ComplaintStatus>
        style={{ marginBottom: 16 }}
        value={status}
        onChange={setStatus}
        options={complaintStatuses.map((s) => ({ value: s, label: s }))}
      />

      {complaints.error && <Alert type="error" title={getErrorMessage(complaints.error)} style={{ marginBottom: 16 }} />}

      <Card>
        <Table<Complaint>
          rowKey="id"
          loading={complaints.isLoading}
          columns={columns}
          dataSource={complaints.data ?? []}
          expandable={{
            rowExpandable: (row) => row.description !== null || row.resolutionNote !== null,
            expandedRowRender: (row) => (
              <div>
                {row.description !== null && (
                  <Typography.Paragraph style={{ marginBottom: 4 }}>
                    <strong>Buyer:</strong> {row.description}
                  </Typography.Paragraph>
                )}
                {row.resolutionNote !== null && (
                  <Typography.Paragraph style={{ marginBottom: 0 }}>
                    <strong>Our note:</strong> {row.resolutionNote}
                  </Typography.Paragraph>
                )}
              </div>
            ),
          }}
          pagination={{ pageSize: 50, hideOnSinglePage: true }}
          locale={{ emptyText: status === "Open" ? "No open complaints." : "Nothing here yet." }}
          scroll={{ x: true }}
        />
      </Card>

      {photoFor !== null && <ComplaintPhotoModal complaintId={photoFor} onClose={() => setPhotoFor(null)} />}
      <Modal
        title={sourceFor === null ? "" : `Where the ${sourceFor.productNameEn} came from`}
        open={sourceFor !== null}
        onCancel={() => setSourceFor(null)}
        footer={null}
        destroyOnHidden
      >
        {sourceFor !== null && <DeliverySources deliveryId={sourceFor.deliveryId} productId={sourceFor.productId} />}
      </Modal>
      {resolving !== null && <ResolveComplaintModal complaint={resolving} onClose={() => setResolving(null)} />}
    </>
  );
}
