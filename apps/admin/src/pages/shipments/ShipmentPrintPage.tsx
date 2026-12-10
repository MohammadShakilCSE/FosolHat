import { PrinterOutlined } from "@ant-design/icons";
import { Alert, Button, Spin } from "antd";
import { useParams } from "react-router";
import { api } from "../../api";
import { getErrorMessage } from "../../common/errors";
import { formatDateTime } from "../../common/format";
import { shipmentStatusLabel } from "../../common/shipmentStatus";
import { colors, fonts } from "../../theme";
// The loading list uses the same A4 sheet layout as the printed invoice.
import "../invoices/invoicePrint.css";

/**
 * A truck's loading list on a plain A4 page: every buyer on the truck with their crate codes and a box to tick,
 * plus signature lines for the hub agent and the truck driver. Opened in a new tab from the shipment card.
 */
export function ShipmentPrintPage() {
  const { shipmentId = "" } = useParams();
  const shipment = api.useQuery("get", "/admin/shipments/{shipmentId}", { params: { path: { shipmentId } } });

  if (shipment.isLoading) {
    return <Spin style={{ display: "block", margin: 64 }} />;
  }
  if (shipment.error || shipment.data === undefined) {
    return <Alert type="error" title={getErrorMessage(shipment.error)} style={{ margin: 32 }} />;
  }

  const truck = shipment.data;

  return (
    <div className="invoice-print">
      <div className="invoice-print__toolbar">
        <Button type="primary" icon={<PrinterOutlined />} onClick={() => window.print()}>
          Print or save as PDF
        </Button>
      </div>

      <article className="invoice-print__page">
        <header className="invoice-print__header">
          <div>
            <div style={{ fontFamily: fonts.display, fontSize: 26, fontWeight: 700 }}>
              <span style={{ color: colors.primaryDark }}>Fosol</span> <span style={{ color: colors.accentDark }}>Hat</span>
            </div>
            <div className="invoice-print__muted">Truck loading list</div>
          </div>
          <div style={{ textAlign: "right" }}>
            <div style={{ fontSize: 22, fontWeight: 700 }}>{truck.vehicleNumber}</div>
            <div>{truck.hubName ?? "Unknown hub"} → Dhaka depot</div>
            <div className="invoice-print__muted">{shipmentStatusLabel(truck.status)}</div>
          </div>
        </header>

        <section className="invoice-print__parties">
          <div>
            <div className="invoice-print__label">Truck driver</div>
            <div style={{ fontWeight: 700 }}>{truck.truckDriverName}</div>
            <div>{truck.truckDriverPhone}</div>
          </div>
          <dl className="invoice-print__facts">
            <dt>Buyers</dt>
            <dd>{truck.deliveries.length}</dd>
            <dt>Crates</dt>
            <dd>{truck.crateCount}</dd>
            <dt>Left the hub</dt>
            <dd>{formatDateTime(truck.dispatchedAt)}</dd>
          </dl>
        </section>

        <table className="invoice-print__lines">
          <thead>
            <tr>
              <th>#</th>
              <th>Buyer</th>
              <th>Area</th>
              <th>Crates</th>
              <th style={{ textAlign: "center" }}>Loaded</th>
            </tr>
          </thead>
          <tbody>
            {truck.deliveries.map((delivery, index) => (
              <tr key={delivery.deliveryId}>
                <td>{index + 1}</td>
                <td style={{ fontWeight: 600 }}>{delivery.organizationName}</td>
                <td>{delivery.area}</td>
                <td>
                  {delivery.crateCodes.join(", ")}{" "}
                  <span className="invoice-print__muted">({delivery.crateCodes.length})</span>
                </td>
                {/* A box to tick by hand at the truck; already ticked when every crate was scanned in the field app. */}
                <td style={{ textAlign: "center", fontSize: 18 }}>
                  {delivery.loadedCrateCodes.length === delivery.crateCodes.length && delivery.crateCodes.length > 0 ? "☑" : "☐"}
                </td>
              </tr>
            ))}
          </tbody>
        </table>

        {truck.deliveries.length === 0 && <p className="invoice-print__muted">Nothing is loaded on this truck yet.</p>}

        <footer className="invoice-print__footer" style={{ display: "flex", justifyContent: "space-between", gap: 48 }}>
          <SignatureLine label="Hub agent" />
          <SignatureLine label="Truck driver" />
          <SignatureLine label="Received at the Dhaka depot" />
        </footer>
      </article>
    </div>
  );
}

function SignatureLine({ label }: { label: string }) {
  return (
    <div style={{ flex: 1, paddingTop: 40 }}>
      <div style={{ borderTop: "1px solid #1d2a21", paddingTop: 4 }}>{label}</div>
    </div>
  );
}
