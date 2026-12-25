export type ProductCategory = {
  id: string;
  name: string;
};

export type ProductImage = {
  id: string;
  url: string;
  altText: string;
};

export type Product = {
  id: string;
  name: string;
  description: string;
  price: number;
  stock: number;
  isActive: boolean;
  category: ProductCategory;
  productImage: ProductImage;
};

export type GetProductsResponse = {
  products: Product[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
};

export type GetProductsParams = {
  pageNumber?: number;
  pageSize?: number;
  searchTerm?: string;
  categoryId?: string;
  minPrice?: number;
  maxPrice?: number;
  isActive?: boolean;
};
