import type { Schema } from "@fosolhat/api-client";
import { App, Button, Flex, Popconfirm, Space, Typography } from "antd";
import { api, queryClient } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";

interface Props {
  order: Schema<"AdminOrderSummaryDto">;
}

/**
 * For an order on hold: when it is cancelled if still unpaid, and buttons to release it now (e.g. the buyer will pay
 * the driver) or cancel it now. It is released by itself as soon as the wallet covers it.
 */
export function HeldOrderActions({ order }: Props) {
  const { message } = App.useApp();
  const release = api.useMutation("post", "/admin/orders/{orderId}/release-hold");
  const cancel = api.useMutation("post", "/admin/orders/{orderId}/cancel-hold");

  async function run(action: typeof release, done: string) {
    try {
      await action.mutateAsync({ params: { path: { orderId: order.id } } });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success(done);
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/orders"] });
    await queryClient.invalidateQueries({ queryKey: ["get", "/admin/orders/demand"] });
  }

  return (
    <Flex vertical gap={4}>
      <Typography.Text type="secondary">Cancelled {formatDateTime(order.holdUntil)} if unpaid</Typography.Text>
      <Space size={4}>
        <Popconfirm
          title="Deliver without waiting for payment?"
          description="The order is locked and delivered; the buyer pays later (e.g. to the driver)."
          okText="Release"
          onConfirm={() => run(release, "Order released")}
        >
          <Button size="small" type="primary" loading={release.isPending}>
            Release
          </Button>
        </Popconfirm>
        <Popconfirm
          title="Cancel this order now?"
          okText="Cancel order"
          okButtonProps={{ danger: true }}
          cancelText="Keep it"
          onConfirm={() => run(cancel, "Order cancelled")}
        >
          <Button size="small" danger loading={cancel.isPending}>
            Cancel
          </Button>
        </Popconfirm>
      </Space>
    </Flex>
  );
}
