import createNextIntlPlugin from "next-intl/plugin";

/** @type {import('next').NextConfig} */
const nextConfig = {
  transpilePackages: ["@repo/components"],
};

const withNextIntl = createNextIntlPlugin();

export default withNextIntl(nextConfig);
