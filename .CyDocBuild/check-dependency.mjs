import {readFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
const work=import.meta.dirname;
const dependency=JSON.parse(await readFile(work+'/dependency.json','utf8'));
const lock=JSON.parse(await readFile(work+'/package-lock.json','utf8'));
const spec=`file:.cache/packages/cydoc-${dependency.version}.tgz`;
const archive=await readFile(work+'/'+spec.slice(5));
const locked=lock.packages['node_modules/cydoc'];
assert.equal(lock.packages[''].dependencies.cydoc,spec,'CyDoc package path must match the pinned version');
assert.equal(locked.version,dependency.version,'CyDoc version must match the pin');
assert.equal(locked.resolved,spec);
assert.equal('sha512-'+createHash('sha512').update(archive).digest('base64'),locked.integrity,'Packed CyDoc differs from the application lockfile');
assert(!lock.packages['node_modules/three'],'Three.js must not be installed in this image/gallery documentation toolchain');
if(process.argv.includes('--installed')){
 try {
  const installed=JSON.parse(await readFile(work+'/node_modules/cydoc/package.json','utf8'));
  const installedLock=JSON.parse(await readFile(work+'/node_modules/.package-lock.json','utf8'));
  assert.equal(installed.version,dependency.version);
  assert.equal(installedLock.packages['node_modules/cydoc'].integrity,locked.integrity);
  await readFile(work+'/node_modules/cydoc/dist/viewer.js');
 } catch {
  console.error('CyDoc installation is missing or outdated; npm ci is required.');
  process.exitCode=1;
 }
}
