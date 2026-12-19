import {defineConfig}from'vite'
import react from'@vitejs/plugin-react'
import fs from'node:fs'
const pkg=JSON.parse(fs.readFileSync(new URL('./package.json',import.meta.url),'utf8'))
export default defineConfig({plugins:[react()],base:'./',define:{__BETA__:JSON.stringify('BETA '+pkg.version.split('.').slice(0,2).join('.'))}})
