import { Alert, Image, Modal, Spin } from "antd";
import { useEffect, useState } from "react";
import { fetchClient } from "../api";

interface Props {
  allocationId: string;
  harvestLogId: string;
  /** "field" for hub agents (only their hub's photos), "admin" for ops. */
  source: "field" | "admin";
  onClose: () => void;
}

/**
 * Shows the hub agent's photo of weighed produce. The photos are private, so an <img> can't load them by address (it
 * wouldn't send the login token): we fetch the file with the token and show it from memory.
 */
export function HarvestPhotoModal({ allocationId, harvestLogId, source, onClose }: Props) {
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let objectUrl: string | null = null;
    const options = { params: { path: { allocationId, harvestLogId } }, parseAs: "blob" as const };

    const request =
      source === "admin"
        ? fetchClient.GET("/admin/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo", options)
        : fetchClient.GET("/field/allocations/{allocationId}/harvest-logs/{harvestLogId}/photo", options);

    request
      .then(({ data }) => {
        if (data === undefined) {
          setFailed(true);
          return;
        }
        objectUrl = URL.createObjectURL(data);
        setUrl(objectUrl);
      })
      .catch(() => setFailed(true));

    // Free the memory when the modal closes.
    return () => {
      if (objectUrl !== null) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [allocationId, harvestLogId, source]);

  return (
    <Modal open title="Photo of the weighing" footer={null} onCancel={onClose} width={720} destroyOnHidden>
      {failed && <Alert type="error" title="The photo could not be loaded." />}
      {!failed && url === null && <Spin />}
      {url !== null && <Image src={url} alt="Weighed produce" style={{ maxHeight: 600 }} />}
    </Modal>
  );
}
