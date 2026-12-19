// Input validation for every IPC call that carries data from the renderer.
const{z}=require('zod');
const obj=z.object({}).passthrough();
module.exports={
  save:obj,
  backupNow:obj,
  use:z.tuple([z.string().min(1).max(1000),z.boolean().optional(),obj.nullable().optional()]),
  readBackup:z.string().regex(/^handy-paper-forces-\d{4}-\d{2}-\d{2}\.json$/),
  log:z.string().max(8000),
  popout:z.object({pid:z.string().max(200),authId:z.string().max(200).nullish(),authH:z.string().max(64).nullish()}),
  fileAdd:z.object({pid:z.string().min(1).max(200),scope:z.enum(['project','part','estimate']).optional()}),
  fileRel:z.object({rel:z.string().min(1).max(500)}),
  openLink:z.string().max(2000),
  mailto:z.object({to:z.string().max(500).nullish(),subject:z.string().max(500).nullish(),body:z.string().max(8000).nullish()}),
  print:z.object({landscape:z.boolean().nullish()}),
  pdf:z.object({name:z.string().max(200),client:z.string().max(200).nullish(),email:z.boolean().nullish(),to:z.string().max(500).nullish(),subject:z.string().max(500).nullish(),body:z.string().max(8000).nullish()})
};
