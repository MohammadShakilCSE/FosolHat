import type { Schema } from "@fosolhat/api-client";
import { CameraOutlined, CheckCircleFilled, EnvironmentOutlined } from "@ant-design/icons";
import { App, Button, Flex, Form, Input, InputNumber, Modal, Typography } from "antd";
import { useEffect, useRef, useState } from "react";
import { api, queryClient } from "../api";
import { getErrorMessage } from "../common/errors";
import { formatTaka } from "../common/format";

type Delivery = Schema<"DeliveryDto">;

// The same limit as the API (ImageFormat.MaxSizeInBytes), checked here too so a big photo isn't sent at all.
const maxPhotoBytes = 5 * 1024 * 1024;

interface Location {
  latitude: number;
  longitude: number;
}

// "finding" while the phone looks for its GPS position; "unavailable" when the driver said no or there is no signal.
type LocationStatus = "finding" | "found" | "unavailable";

interface CompleteFormValues {
  receiverName: string;
  // The accepted quantity per product, keyed by product id.
  accepted: Record<string, number>;
  note?: string;
}

interface Props {
  delivery: Delivery;
  onClose: () => void;
}

/**
 * At the buyer's door: who received it, and how much of each product they accepted (anything refused goes back).
 * Every quantity starts at what was ordered; the buyer pays for the accepted quantities only.
 * Proof of delivery: a photo at the door (sent as soon as it is taken) and the phone's GPS position (sent with the
 * hand-over when the driver allows it). The photo is only required when ops turn on fulfillment.proof_photo_required.
 */
export function CompleteDeliveryModal({ delivery, onClose }: Props) {
  const { message } = App.useApp();
  const [form] = Form.useForm<CompleteFormValues>();
  const complete = api.useMutation("post", "/field/deliveries/{deliveryId}/complete");
  const uploadPhoto = api.useMutation("post", "/field/deliveries/{deliveryId}/photo");
  const photoInput = useRef<HTMLInputElement>(null);
  const [hasPhoto, setHasPhoto] = useState(delivery.hasProofPhoto);
  const [location, setLocation] = useState<Location | null>(null);
  const [locationStatus, setLocationStatus] = useState<LocationStatus>("finding");

  // Ask the phone for its position once, when the modal opens. The browser asks the driver for permission the first time.
  useEffect(() => {
    if (!("geolocation" in navigator)) {
      setLocationStatus("unavailable");
      return;
    }

    navigator.geolocation.getCurrentPosition(
      (position) => {
        setLocation({ latitude: position.coords.latitude, longitude: position.coords.longitude });
        setLocationStatus("found");
      },
      () => setLocationStatus("unavailable"),
      { enableHighAccuracy: true, timeout: 15000 },
    );
  }, []);

  async function sendPhoto(file: File) {
    if (file.size > maxPhotoBytes) {
      message.error("The photo must be 5 MB or smaller.");
      return;
    }

    try {
      await uploadPhoto.mutateAsync({
        params: { path: { deliveryId: delivery.id } },
        // The generated type calls a file a "string"; what we really send is the File, inside a FormData.
        body: { photo: file as unknown as string },
        bodySerializer: (body) => {
          const formData = new FormData();
          formData.append("photo", body.photo as unknown as File);
          return formData;
        },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    setHasPhoto(true);
    message.success("Photo saved");
  }

  // Watched so the total below updates while the driver types.
  const accepted = Form.useWatch("accepted", form);

  const initialAccepted: Record<string, number> = {};
  for (const line of delivery.lines) {
    initialAccepted[line.productId] = line.orderedQuantity;
  }

  let total = 0;
  for (const line of delivery.lines) {
    const quantity = accepted?.[line.productId] ?? line.orderedQuantity;
    total += Math.round(quantity * line.unitPrice * 100) / 100;
  }

  async function save(values: CompleteFormValues) {
    const note = values.note !== undefined && values.note.trim() !== "" ? values.note.trim() : null;
    const lines = delivery.lines.map((line) => ({
      productId: line.productId,
      acceptedQuantity: values.accepted[line.productId] ?? 0,
    }));

    try {
      await complete.mutateAsync({
        params: { path: { deliveryId: delivery.id } },
        body: {
          receiverName: values.receiverName,
          lines,
          note,
          latitude: location?.latitude ?? null,
          longitude: location?.longitude ?? null,
        },
      });
    } catch (error) {
      message.error(getErrorMessage(error));
      return;
    }

    message.success("Delivered");
    await queryClient.invalidateQueries({ queryKey: ["get", "/field/deliveries"] });
    onClose();
  }

  return (
    <Modal
      open
      title={`Deliver to ${delivery.organizationName}`}
      okText="Delivered"
      okButtonProps={{ size: "large" }}
      cancelButtonProps={{ size: "large" }}
      onOk={() => form.submit()}
      onCancel={onClose}
      confirmLoading={complete.isPending}
      destroyOnHidden
    >
      <Form<CompleteFormValues>
        form={form}
        layout="vertical"
        initialValues={{ accepted: initialAccepted }}
        onFinish={save}
      >
        <Typography.Text strong style={{ display: "block", marginBottom: 8 }}>
          Accepted by the buyer
        </Typography.Text>
        {delivery.lines.map((line) => (
          <Flex key={line.productId} justify="space-between" align="center" gap={12} style={{ marginBottom: 8 }}>
            <span>
              {line.productNameBn} · {line.productNameEn}
              <Typography.Text type="secondary" style={{ display: "block", fontSize: 12 }}>
                Ordered {line.orderedQuantity} {line.unit}
              </Typography.Text>
            </span>
            <Form.Item
              name={["accepted", line.productId]}
              rules={[{ required: true, message: "Required" }]}
              style={{ marginBottom: 0 }}
            >
              <InputNumber
                size="large"
                min={0}
                max={line.orderedQuantity}
                precision={line.unit === "Kg" ? undefined : 0}
                inputMode="decimal"
                suffix={line.unit}
                style={{ width: 140 }}
              />
            </Form.Item>
          </Flex>
        ))}

        <Typography.Paragraph style={{ marginTop: 12 }}>
          Buyer pays <strong>{formatTaka(total)}</strong>
        </Typography.Paragraph>

        <Flex gap={12} align="center" wrap style={{ marginBottom: 16 }}>
          {/* capture="environment" opens the back camera on phones; on a computer it is a normal file picker. */}
          <input
            ref={photoInput}
            type="file"
            accept="image/jpeg,image/png,image/webp"
            capture="environment"
            style={{ display: "none" }}
            onChange={(event) => {
              const file = event.target.files?.[0];
              // Clear it so choosing the same file again still triggers onChange.
              event.target.value = "";
              if (file !== undefined) {
                void sendPhoto(file);
              }
            }}
          />
          <Button
            size="large"
            icon={hasPhoto ? <CheckCircleFilled style={{ color: "#52c41a" }} /> : <CameraOutlined />}
            loading={uploadPhoto.isPending}
            onClick={() => photoInput.current?.click()}
          >
            {hasPhoto ? "Retake photo" : "Photo at the door"}
          </Button>
          <Typography.Text type={locationStatus === "found" ? "success" : "secondary"}>
            <EnvironmentOutlined />{" "}
            {locationStatus === "finding" && "Finding location…"}
            {locationStatus === "found" && "Location found"}
            {locationStatus === "unavailable" && "Location not shared"}
          </Typography.Text>
        </Flex>

        <Form.Item name="receiverName" label="Received by" rules={[{ required: true, min: 2, max: 100 }]}>
          <Input size="large" placeholder="Name of the person who signed" />
        </Form.Item>
        <Form.Item name="note" label="Note" rules={[{ max: 300 }]}>
          <Input.TextArea rows={2} placeholder="Optional, e.g. why something was refused" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
