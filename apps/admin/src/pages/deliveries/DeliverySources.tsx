import type { Schema } from "@fosolhat/api-client";
import { Alert, Button, Flex, Spin, Typography } from "antd";
import { useState } from "react";
import { api } from "../../api";
import { HarvestPhotoModal } from "../../common/HarvestPhotoModal";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";

type ProductSources = Schema<"ProductSourcesDto">;
type HarvestSource = Schema<"HarvestSourceDto">;

/**
 * "Where it came from": for each product of a delivery, the farmers whose harvest of it was accepted at the delivery's
 * hub that week. Used in the opened delivery row and, for one product, next to a complaint.
 */
export function DeliverySources({ deliveryId, productId }: { deliveryId: string; productId?: string }) {
  const sources = api.useQuery("get", "/admin/deliveries/{deliveryId}/sources", { params: { path: { deliveryId } } });
  const [photo, setPhoto] = useState<HarvestSource | null>(null);

  if (sources.isLoading) {
    return <Spin />;
  }
  if (sources.error || sources.data === undefined) {
    return <Alert type="error" title={getErrorMessage(sources.error)} />;
  }

  if (sources.data.hubId === null) {
    return <Typography.Text type="secondary">No hub was chosen for this delivery, so its farmers can't be found.</Typography.Text>;
  }

  // With a productId (a complaint), only that product is shown.
  const products = sources.data.products.filter((product) => productId === undefined || product.productId === productId);

  return (
    <Flex vertical gap={12}>
      {products.map((product) => (
        <ProductSourcesBlock key={product.productId} product={product} onShowPhoto={setPhoto} />
      ))}
      {photo !== null && photo.photoHarvestLogId !== null && (
        <HarvestPhotoModal
          allocationId={photo.allocationId}
          harvestLogId={photo.photoHarvestLogId}
          source="admin"
          onClose={() => setPhoto(null)}
        />
      )}
    </Flex>
  );
}

function ProductSourcesBlock({ product, onShowPhoto }: { product: ProductSources; onShowPhoto: (source: HarvestSource) => void }) {
  let summary = "From one or more of these farmers (crates aren't linked to weighings):";
  if (product.farmers.length === 0) {
    summary = "Nothing of this was weighed at the hub this week.";
  } else if (product.farmers.length === 1) {
    summary = "From this farmer:";
  }

  return (
    <div>
      <Typography.Text strong>
        {product.productNameEn} · {product.productNameBn}
      </Typography.Text>
      <Typography.Paragraph type="secondary" style={{ margin: "2px 0 4px" }}>
        {summary}
      </Typography.Paragraph>
      {product.farmers.map((farmer) => (
        <Flex key={farmer.farmerId} justify="space-between" align="center" gap={8} wrap style={{ padding: "4px 0" }}>
          <div>
            <Typography.Text>{farmer.farmerName}</Typography.Text>
            <Typography.Text type="secondary">
              {" "}
              · {farmer.village} · {farmer.farmerPhone}
            </Typography.Text>
            <div>
              <Typography.Text type="secondary">
                Grade A {farmer.gradeAQuantity} {product.unit} · Grade B {farmer.gradeBQuantity} {product.unit} · weighed{" "}
                {formatDateTime(farmer.lastWeighedAt)}
              </Typography.Text>
            </div>
          </div>
          {farmer.photoHarvestLogId !== null && (
            <Button size="small" onClick={() => onShowPhoto(farmer)}>
              Harvest photo
            </Button>
          )}
        </Flex>
      ))}
    </div>
  );
}
