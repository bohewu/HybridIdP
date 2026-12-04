import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
    plugins: [vue()],
    resolve: {
        alias: {
            '@': fileURLToPath(new URL('./src', import.meta.url))
        }
    },
    test: {
        environment: 'happy-dom',
        // Let happy-dom own storage before its browser globals are installed.
        execArgv: ['--no-experimental-webstorage'],
        globals: true,
        watch: false,
        include: ['src/**/*.{test,spec}.{js,ts}']
    }
})
