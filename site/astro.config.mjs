import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import starlightLinksValidator from 'starlight-links-validator';

export default defineConfig({
  site: 'https://chkrishna2001.github.io',
  base: '/openertool',
  integrations: [
    starlight({
      title: 'Opener',
      description: 'Documentation for o, a command-line key vault that acts on what it stores.',
      social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/chkrishna2001/openertool' }],
      plugins: [starlightLinksValidator()],
      sidebar: [
        { label: 'Start here', items: ['install', 'getting-started'] },
        {
          label: 'Key types',
          items: [
            'key-types',
            'key-types/web-path',
            'key-types/local-path',
            'key-types/data',
            'key-types/json-data',
            'key-types/rest',
            'key-types/email-template',
            'key-types/calendar-event',
            'key-types/totp',
            'key-types/template',
          ],
        },
        {
          label: 'Using keys',
          items: ['guides/placeholders', 'guides/key-references', 'guides/picker', 'guides/large-values', 'guides/agents-and-scripts'],
        },
        {
          label: 'Your vault',
          items: ['vault/security', 'vault/portable-mode', 'vault/backup', 'vault/sync', 'vault/moving-machines'],
        },
        { label: 'Reference', items: ['reference/commands', 'reference/configuration', 'reference/key-builder', 'troubleshooting'] },
      ],
    }),
  ],
});
