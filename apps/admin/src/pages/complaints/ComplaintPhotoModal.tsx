import { Alert, Image, Modal, Spin } from "antd";
import { useEffect, useState } from "react";
import { fetchClient } from "../../api";

interface Props {
  complaintId: string;
  onClose: () => void;
}

/**
 * Shows a complaint photo. The photos are private, so an <img> can't load them by address (it wouldn't send the login
 * token): we fetch the file with the token and show it from memory.
 */
export function ComplaintPhotoModal({ complaintId, onClose }: Props) {
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let objectUrl: string | null = null;

    fetchClient
      .GET("/admin/complaints/{complaintId}/photo", { params: { path: { complaintId } }, parseAs: "blob" })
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
  }, [complaintId]);

  return (
    <Modal open title="Photo" footer={null} onCancel={onClose} width={720} destroyOnHidden>
      {failed && <Alert type="error" title="The photo could not be loaded." />}
      {!failed && url === null && <Spin />}
      {url !== null && <Image src={url} alt="Complaint photo" style={{ maxHeight: 600 }} />}
    </Modal>
  );
}
