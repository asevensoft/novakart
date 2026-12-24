const base = process.env.API_URL;
const prefix = `api/v1`;

// Mirrors only the endpoints the API exposes today.
// Add new routes here when the matching backend endpoint exists.
export const apiRoutes = {
  products: {
    list: `${base}/${prefix}/products`,
  },
} as const;
