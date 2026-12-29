export interface StylePhoto {
  id: string;
  alt: string;
  cropX: number;
  cropY: number;
}

export interface StyleOptionValue {
  name: string;
  available: boolean;
  photoId: string | null;
}

export interface StyleOption {
  name: string;
  values: StyleOptionValue[];
}

export interface StyleDetails {
  name: string;
  description: string;
  categoryId: string | null;
  price: number | null;
  previousPrice: number | null;
  currency: string;
  productionDays: number | null;
  available: boolean;
  photos: StylePhoto[];
  options: StyleOption[];
  requiredMeasurements: string[];
  fabricProvider?: string;
  fabricPrice?: number | null;
  measurementGuide?: string | null;
}

export interface PublicStyle {
  id: string;
  slug: string;
  publishedAtUtc: string;
  featuredOrder: number | null;
  orderable: boolean;
  details: StyleDetails;
}

export interface ManagedStyle {
  photoLimit?: number | null;
  id: string;
  slug: string | null;
  version: number;
  status: 'draft' | 'pending' | 'published';
  draft: StyleDetails;
  live: StyleDetails | null;
  featuredOrder: number | null;
  publishedAtUtc: string | null;
}

export interface CatalogCategory {
  platform?: boolean;
  id: string;
  name: string;
  active: boolean;
  sortOrder: number;
}

export interface CatalogPage<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}
