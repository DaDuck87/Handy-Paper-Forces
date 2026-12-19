const test=require('node:test'),assert=require('node:assert/strict'),S=require('../electron/schemas.cjs');
test('IPC schemas accept good input and reject bad input',()=>{
  assert.ok(S.save.safeParse({docs:[]}).success);assert.ok(!S.save.safeParse('x').success);assert.ok(!S.save.safeParse(null).success);
  assert.ok(S.use.safeParse(['C:/data',true,{docs:[]}]).success);assert.ok(S.use.safeParse(['C:/data',false,undefined]).success);assert.ok(!S.use.safeParse(['',true]).success);
  assert.ok(S.readBackup.safeParse('handy-paper-forces-2026-10-04.json').success);assert.ok(!S.readBackup.safeParse('../../etc/passwd').success);
  assert.ok(S.pdf.safeParse({name:'Invoice 1',client:'Ann',email:true,to:'a@b.c',subject:'s',body:'b'}).success);assert.ok(!S.pdf.safeParse({name:5}).success);assert.ok(!S.pdf.safeParse({name:'x'.repeat(300)}).success);
  assert.ok(S.mailto.safeParse({to:'a@b.c',subject:'s',body:'b'}).success);assert.ok(!S.mailto.safeParse({to:5}).success);
  assert.ok(!S.log.safeParse('x'.repeat(9000)).success)});
