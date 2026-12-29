import { defineCollection } from 'astro:content';
import { docsLoader } from '@astrojs/starlight/loaders';
import { docsSchema } from '@astrojs/starlight/schema';
import { docsVersionsLoader } from 'starlight-versions/loader';
import { versions } from '../versions.mjs';

export const collections = {
  docs: defineCollection({ loader: docsLoader(), schema: docsSchema() }),
  ...(versions.length > 0 && { versions: defineCollection({ loader: docsVersionsLoader() }) }),
};
