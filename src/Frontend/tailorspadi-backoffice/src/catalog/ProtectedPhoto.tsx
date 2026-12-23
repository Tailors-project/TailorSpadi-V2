import { useEffect, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { GarmentPhoto, useAuth, type StylePhoto } from 'tailorspadi-shared';
import { stylesPath } from './catalog';

/** Draft photos require the owner's access token, including inside the mobile preview. */
export function ProtectedPhoto({
  styleId,
  photo,
  name,
  full,
}: {
  styleId: string;
  photo?: StylePhoto;
  name: string;
  full?: boolean;
}) {
  const { api } = useAuth();
  const [source, setSource] = useState<{ blob: Blob; url: string }>();
  const image = useQuery({
    queryKey: ['backoffice', 'photo', styleId, photo?.id],
    enabled: Boolean(photo),
    staleTime: Infinity,
    queryFn: async ({ signal }) =>
      (await api.get<Blob>(`${stylesPath}/${styleId}/photos/${photo!.id}`, { responseType: 'blob', signal }))
        .data,
  });
  useEffect(() => {
    if (!image.data) return;
    const url = URL.createObjectURL(image.data);
    setSource({ blob: image.data, url });
    return () => URL.revokeObjectURL(url);
  }, [image.data]);
  if (photo && image.isError)
    return (
      <span className="studio-photo-error" role="img" aria-label="Photo unavailable">
        Photo unavailable
      </span>
    );
  if (photo && (!source || source.blob !== image.data))
    return <div className="studio-photo-loading" aria-label="Loading photo" />;
  return (
    <GarmentPhoto
      src={photo && source?.url}
      name={photo?.alt || name}
      cropX={photo?.cropX}
      cropY={photo?.cropY}
      full={full}
    />
  );
}
