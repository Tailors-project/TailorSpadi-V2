interface GarmentPhotoProps {
  src?: string | null;
  name: string;
  cropX?: number;
  cropY?: number;
  full?: boolean;
}

/** Catalog cards use the tailor's crop. Detail views always show the whole garment. */
export function GarmentPhoto({ src, name, cropX = 50, cropY = 50, full = false }: GarmentPhotoProps) {
  const frame = { display: 'block', width: '100%', aspectRatio: '4 / 5', backgroundColor: '#eeeae2' };
  if (!src) {
    return <div style={{ ...frame, display: 'grid', placeItems: 'center', color: '#655f54' }}>No photo</div>;
  }
  return (
    <img
      src={src}
      alt={name}
      loading="lazy"
      decoding="async"
      style={{
        ...frame,
        objectFit: full ? 'contain' : 'cover',
        objectPosition: full ? 'center' : `${cropX}% ${cropY}%`,
      }}
    />
  );
}
