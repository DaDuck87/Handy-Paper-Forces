const{app,BrowserWindow,ipcMain,dialog,shell,Menu}=require('electron');
const path=require('path'),fs=require('fs'),os=require('os');
const S=require('./schemas.cjs');
const BETA='BETA '+app.getVersion().split('.').slice(0,2).join('.');
const FILE='handy-paper-forces-data.json',BRE=/^handy-paper-forces-\d{4}-\d{2}-\d{2}\.json$/;
const cfgPath=()=>path.join(app.getPath('userData'),'config.json');
const readCfg=()=>{try{return JSON.parse(fs.readFileSync(cfgPath(),'utf8'))}catch{return{}}};
const writeCfg=o=>fs.writeFileSync(cfgPath(),JSON.stringify({...readCfg(),...o}));
const folder=()=>readCfg().folder||app.getPath('userData');
const file=f=>path.join(f||folder(),FILE);
const read=f=>{try{return JSON.parse(fs.readFileSync(file(f),'utf8'))}catch{return null}};
const write=(d,f)=>{const p=file(f);fs.mkdirSync(path.dirname(p),{recursive:true});fs.writeFileSync(p+'.tmp',JSON.stringify(d));fs.renameSync(p+'.tmp',p)};
// ---- logging / crash capture
const logDir=()=>path.join(app.getPath('userData'),'logs');
const logLine=(kind,err)=>{try{fs.mkdirSync(logDir(),{recursive:true});fs.appendFileSync(path.join(logDir(),'app.log'),`${new Date().toISOString()} [${kind}] ${(err&&err.stack)||err}\n`)}catch{}};
process.on('uncaughtException',e=>logLine('uncaughtException',e));
process.on('unhandledRejection',e=>logLine('unhandledRejection',e));
// ---- automatic backups: one file per day, last 30 kept
const bdir=()=>readCfg().backupFolder||path.join(folder(),'backups');
const listBackups=()=>{try{return fs.readdirSync(bdir()).filter(f=>BRE.test(f)).sort().reverse().map(f=>{const st=fs.statSync(path.join(bdir(),f));return{name:f,size:st.size,mtime:st.mtimeMs}})}catch{return[]}};
const info=()=>({folder:bdir(),files:listBackups()});
let lastBackup=0,mem=null,memM=0,wq=Promise.resolve();
const fstat=()=>{try{return fs.statSync(file()).mtimeMs}catch{return 0}};
const readCached=()=>{const t=fstat();if(mem&&t===memM)return mem;const d=read();mem=d;memM=t;return d};
const writeAsync=str=>{const p=file();return wq=wq.then(async()=>{await fs.promises.mkdir(path.dirname(p),{recursive:true});await fs.promises.writeFile(p+'.tmp',str);await fs.promises.rename(p+'.tmp',p)})};
const notify=sender=>BrowserWindow.getAllWindows().forEach(x=>{if(!x.isDestroyed()&&x.webContents!==sender)x.webContents.send('hpf:changed')});
function backup(d,force,str){
  if(!d||(!force&&Date.now()-lastBackup<600000))return;lastBackup=Date.now();
  try{const n=new Date(),day=[n.getFullYear(),String(n.getMonth()+1).padStart(2,'0'),String(n.getDate()).padStart(2,'0')].join('-');
    fs.mkdirSync(bdir(),{recursive:true});fs.writeFileSync(path.join(bdir(),`handy-paper-forces-${day}.json`),str||JSON.stringify(d));
    const all=fs.readdirSync(bdir()).filter(f=>BRE.test(f)).sort();all.slice(0,Math.max(0,all.length-30)).forEach(f=>fs.unlinkSync(path.join(bdir(),f)));}catch(e){logLine('backup',e)}
}
ipcMain.handle('hpf:load',()=>{const data=readCached();backup(data,true);return{data,folder:folder()}});
ipcMain.handle('hpf:rev',()=>{const d=readCached();return d?(d.rev||0):0});
ipcMain.on('hpf:confirmSync',(e,msg)=>{const win=BrowserWindow.fromWebContents(e.sender);e.returnValue=dialog.showMessageBoxSync(win,{type:'question',buttons:['Cancel','OK'],defaultId:1,cancelId:0,noLink:true,message:String(msg||'').slice(0,2000)})===1});
ipcMain.on('hpf:alertSync',(e,msg)=>{const win=BrowserWindow.fromWebContents(e.sender);dialog.showMessageBoxSync(win,{type:'info',buttons:['OK'],noLink:true,message:String(msg||'').slice(0,2000)});e.returnValue=true});
ipcMain.on('hpf:saveSync',(e,d)=>{try{const obj=S.save.parse(d),str=JSON.stringify(obj),p=file();fs.mkdirSync(path.dirname(p),{recursive:true});fs.writeFileSync(p+'.tmp',str);fs.renameSync(p+'.tmp',p);mem=obj;memM=fstat();e.returnValue=true}catch(err){logLine('saveSync',err);e.returnValue=false}});
ipcMain.handle('hpf:save',async(e,d)=>{const obj=S.save.parse(d),str=JSON.stringify(obj);await writeAsync(str);mem=obj;memM=fstat();backup(obj,false,str);notify(e.sender);return true});
ipcMain.handle('hpf:pick',async()=>{const r=await dialog.showOpenDialog({title:'Choose data folder',properties:['openDirectory','createDirectory']});if(r.canceled||!r.filePaths[0])return null;return{folder:r.filePaths[0],exists:fs.existsSync(file(r.filePaths[0]))}});
ipcMain.handle('hpf:use',(e,f,copy,d)=>{const[ff,cc,dd]=S.use.parse([f,copy,d]);if(cc){write(dd,ff);try{const src=filesDir();if(fs.existsSync(src))fs.cpSync(src,path.join(ff,'files'),{recursive:true})}catch(e2){logLine('files-copy-failed',e2)}}writeCfg({folder:ff});mem=null;return{data:read(ff),folder:ff}});
ipcMain.handle('hpf:backups',()=>info());
ipcMain.handle('hpf:backupNow',(e,d)=>{backup(S.backupNow.parse(d),true);return info()});
ipcMain.handle('hpf:pickBackup',async()=>{const r=await dialog.showOpenDialog({title:'Choose backup folder',properties:['openDirectory','createDirectory']});if(r.canceled||!r.filePaths[0])return null;writeCfg({backupFolder:r.filePaths[0]});return info()});
ipcMain.handle('hpf:readBackup',(e,name)=>{if(!S.readBackup.safeParse(name).success)return null;try{return JSON.parse(fs.readFileSync(path.join(bdir(),name),'utf8'))}catch{return null}});
ipcMain.handle('hpf:log',(e,msg)=>{logLine('renderer',S.log.parse(String(msg).slice(0,8000)));return true});
// ---- PDF saved to Documents/Handy Paper Forces/<client>/, optional email draft
ipcMain.handle('hpf:pdf',async(e,raw)=>{
  const o=S.pdf.parse(raw),win=BrowserWindow.fromWebContents(e.sender),pdf=await win.webContents.printToPDF({pageSize:'Letter',printBackground:true,preferCSSPageSize:true});
  const safe=s=>String(s||'').replace(/[<>:"/\\|?*]+/g,'').trim()||'Unnamed';
  const dir=path.join(app.getPath('documents'),'Handy Paper Forces',safe(o.client));fs.mkdirSync(dir,{recursive:true});
  const out=path.join(dir,safe(o.name)+'.pdf');fs.writeFileSync(out,pdf);shell.showItemInFolder(out);
  if(o.email)shell.openExternal(`mailto:${encodeURIComponent(o.to||'')}?subject=${encodeURIComponent(o.subject||'')}&body=${encodeURIComponent(o.body||'')}`);
  return out;
});
ipcMain.handle('hpf:mailto',async(ev,raw)=>{const o=S.mailto.parse(raw);await shell.openExternal(`mailto:${encodeURIComponent(o.to||'')}?subject=${encodeURIComponent(o.subject||'')}&body=${encodeURIComponent(o.body||'')}`);return true});
// ---- native print dialog, with the orientation the on-screen preview is set to
ipcMain.handle('hpf:print',(e,raw)=>{const o=S.print.parse(raw),win=BrowserWindow.fromWebContents(e.sender);
  return new Promise(res=>{try{win.webContents.print({silent:false,printBackground:true,landscape:!!o.landscape,pageSize:'Letter'},success=>res(!!success))}catch(err){logLine('print',err);res(false)}})});
// ---- diagnostics export (version, OS, folders, record counts, recent log)
async function exportDiagnostics(win){
  const r=await dialog.showSaveDialog(win,{title:'Export diagnostics',defaultPath:'handy-paper-forces-diagnostics.txt'});if(r.canceled||!r.filePath)return null;
  const d=read()||{},counts=Object.entries(d).filter(([,v])=>Array.isArray(v)).map(([k,v])=>`  ${k}: ${v.length}`).join('\n');
  let tail='';try{tail=fs.readFileSync(path.join(logDir(),'app.log'),'utf8').split('\n').slice(-200).join('\n')}catch{tail='(no log yet)'}
  fs.writeFileSync(r.filePath,`Handy Paper Forces ${BETA}\nElectron ${process.versions.electron} / Node ${process.versions.node}\n${os.type()} ${os.release()} ${os.arch()}\nData folder: ${folder()}\nBackup folder: ${bdir()}\nBackups: ${listBackups().length}\n\nRecords:\n${counts}\n\nRecent log:\n${tail}\n`);
  return r.filePath;
}
// ---- Gantt pop-out: a normal window created here (same page, same preload), not via window.open
ipcMain.handle('hpf:popout',(e,raw)=>{
  const o=S.popout.parse(raw);
  const pw=new BrowserWindow({width:1600,height:900,minWidth:900,minHeight:500,autoHideMenuBar:true,title:'Gantt',show:false,webPreferences:{contextIsolation:true,nodeIntegration:false,sandbox:true,preload:path.join(__dirname,'preload.cjs')}});
  try{pw.removeMenu()}catch{}
  pw.webContents.setWindowOpenHandler(()=>({action:'deny'}));
  pw.webContents.on('will-navigate',ev=>ev.preventDefault());
  pw.webContents.on('did-fail-load',(ev,code,desc,url)=>logLine('popout-did-fail-load',`${code} ${desc} ${url}`));
  pw.webContents.on('render-process-gone',(ev,d)=>logLine('popout-render-process-gone',JSON.stringify(d)));
  pw.webContents.on('console-message',(ev,level,msg,line,src)=>{if(level>=2)logLine('popout-console',`${msg} (${src}:${line})`)});
  // Some Windows setups (multi-monitor, focus-stealing prevention, or the window simply
  // finishing its first paint before Electron signals ready-to-show) can leave a `show:false`
  // window created but never surfaced, which reads as "the pop-out doesn't show up". Bring it
  // to the front as soon as it's ready, and fall back to forcing it visible shortly after if
  // that event is ever missed (e.g. a slow or failed load).
  const surface=()=>{if(!pw.isDestroyed()){pw.show();pw.focus();pw.moveTop()}};
  pw.once('ready-to-show',surface);
  setTimeout(()=>{if(!pw.isDestroyed()&&!pw.isVisible())surface()},1500);
  pw.loadFile(path.join(__dirname,'..','dist','index.html'),{query:{popout:'gantt',pid:o.pid,authId:o.authId||'',authH:o.authH||''}});
  return true;
});
// ---- project files (PDF / DWG): copied into <data folder>/files/<projectId>/
const filesDir=()=>path.join(folder(),'files');
const safeSeg=s=>String(s).replace(/[^A-Za-z0-9_-]/g,'_').slice(0,80)||'x';
const safeName=s=>String(s).replace(/[<>:"/\\|?*\x00-\x1f]+/g,'_').slice(0,120);
const relFull=rel=>{const base=path.resolve(filesDir()),full=path.resolve(folder(),rel);if(!full.startsWith(base+path.sep))throw new Error('Path is outside the files folder');return full};
ipcMain.handle('hpf:fileAdd',async(e,raw)=>{
  const o=S.fileAdd.parse(raw),broad=o.scope==='part'||o.scope==='estimate',EXT=broad?['pdf','dwg','dxf','png','jpg','jpeg','doc','docx','xls','xlsx','txt','step','stp']:['pdf','dwg'];
  const sub=o.scope==='part'?'parts':o.scope==='estimate'?'estimates':'';
  const r=await dialog.showOpenDialog(BrowserWindow.fromWebContents(e.sender),{title:broad?'Add documentation':'Add PDF or DWG files',properties:['openFile','multiSelections'],filters:[{name:broad?'Documentation and drawings':'PDF and DWG drawings',extensions:EXT}]});
  if(r.canceled)return[];
  const dir=path.join(filesDir(),...(sub?[sub]:[]),safeSeg(o.pid));fs.mkdirSync(dir,{recursive:true});const out=[];
  for(const src of r.filePaths){
    const ext=path.extname(src).slice(1).toLowerCase();if(!EXT.includes(ext))continue;
    const st=fs.statSync(src);if(!st.isFile()||st.size>1024*1024*1024)continue;
    const id=require('crypto').randomUUID(),stored=`${id.slice(0,8)}-${safeName(path.basename(src))}`;
    fs.copyFileSync(src,path.join(dir,stored));
    out.push({id,name:path.basename(src),ext,size:st.size,rel:`files/${sub?sub+'/':''}${safeSeg(o.pid)}/${stored}`,addedAt:Date.now()});
  }
  return out;
});
ipcMain.handle('hpf:openLink',(e,raw)=>{const url=S.openLink.parse(raw);if(/^https?:\/\//i.test(url))shell.openExternal(url);return true});
ipcMain.handle('hpf:fileOpen',async(e,raw)=>{const o=S.fileRel.parse(raw),full=relFull(o.rel);if(!fs.existsSync(full))return'missing';const err=await shell.openPath(full);return err||'ok'});
ipcMain.handle('hpf:fileShow',(e,raw)=>{const o=S.fileRel.parse(raw),full=relFull(o.rel);if(!fs.existsSync(full))return false;shell.showItemInFolder(full);return true});
ipcMain.handle('hpf:fileDelete',(e,raw)=>{const o=S.fileRel.parse(raw),full=relFull(o.rel);if(fs.existsSync(full))fs.unlinkSync(full);return true});
ipcMain.handle('hpf:diagnostics',e=>exportDiagnostics(BrowserWindow.fromWebContents(e.sender)));
// ---- native menu: every item sends an action name to the app
function buildMenu(win){
  const send=a=>()=>win.webContents.send('hpf:menu',a),mac=process.platform==='darwin';
  Menu.setApplicationMenu(Menu.buildFromTemplate([...(mac?[{role:'appMenu'}]:[]),
    {label:'File',submenu:[{label:'New',accelerator:'CmdOrCtrl+N',click:send('new')},{label:'Save',accelerator:'CmdOrCtrl+S',click:send('save')},{label:'Print…',accelerator:'CmdOrCtrl+P',click:send('print')},{label:'Print Preview…',accelerator:'CmdOrCtrl+Shift+P',click:send('preview')},{label:'Export…',accelerator:'CmdOrCtrl+Shift+E',click:send('export')},{type:'separator'},{label:'Settings',accelerator:'CmdOrCtrl+,',click:send('settings')},{type:'separator'},mac?{role:'close'}:{role:'quit'}]},
    {label:'Edit',submenu:[{role:'undo'},{role:'redo'},{type:'separator'},{role:'cut'},{role:'copy'},{role:'paste'},{role:'selectAll'},{type:'separator'},{label:'Search',accelerator:'CmdOrCtrl+F',click:send('search')}]},
    {label:'View',submenu:[{role:'resetZoom'},{role:'zoomIn'},{role:'zoomOut'},{type:'separator'},{role:'togglefullscreen'}]},
    {label:'Window',submenu:[{role:'minimize'},{role:'zoom'}]},
    {label:'Help',submenu:[{label:'Export diagnostics…',click:()=>exportDiagnostics(win)},{label:'Open logs folder',click:()=>{fs.mkdirSync(logDir(),{recursive:true});shell.openPath(logDir())}},{label:'About',click:()=>dialog.showMessageBox(win,{type:'info',title:'About',message:'Handy Paper Forces',detail:`Version ${BETA}\nData folder: ${folder()}`})}]}]));
}
function create(){
  const st=readCfg().win||{};
  const w=new BrowserWindow({width:st.width||1400,height:st.height||920,x:st.x,y:st.y,minWidth:1050,minHeight:700,title:'Handy Paper Forces',webPreferences:{contextIsolation:true,nodeIntegration:false,sandbox:true,preload:path.join(__dirname,'preload.cjs')}});
  if(st.max)w.maximize();
  buildMenu(w);
  let t;const saveState=()=>{if(w.isDestroyed())return;try{writeCfg({win:{...w.getNormalBounds(),max:w.isMaximized()}})}catch{}};
  ['resize','move'].forEach(ev=>w.on(ev,()=>{clearTimeout(t);t=setTimeout(saveState,400)}));w.on('close',saveState);
  w.webContents.on('render-process-gone',(e,d)=>logLine('render-process-gone',JSON.stringify(d)));
  w.webContents.setWindowOpenHandler(()=>({action:'deny'}));
  w.webContents.on('will-navigate',e=>e.preventDefault());
  w.loadFile(path.join(__dirname,'..','dist','index.html'));
}
// ---- auto-update (electron-updater, reading releases from the GitHub repo set under build.publish in package.json)
function setupUpdater(){
  try{
    const{autoUpdater}=require('electron-updater');
    autoUpdater.autoDownload=true;
    autoUpdater.autoInstallOnAppQuit=true;
    const push=(state,extra)=>BrowserWindow.getAllWindows().forEach(w=>{if(!w.isDestroyed())w.webContents.send('hpf:updateStatus',{state,...extra})});
    autoUpdater.on('checking-for-update',()=>push('checking'));
    autoUpdater.on('update-available',info=>push('available',{version:info&&info.version}));
    autoUpdater.on('update-not-available',()=>push('none'));
    autoUpdater.on('error',err=>{logLine('autoUpdater',err);push('error',{message:String((err&&err.message)||err)})});
    autoUpdater.on('download-progress',p=>push('downloading',{percent:Math.round((p&&p.percent)||0)}));
    autoUpdater.on('update-downloaded',info=>push('ready',{version:info&&info.version}));
    ipcMain.handle('hpf:checkForUpdate',async()=>{try{await autoUpdater.checkForUpdates()}catch(e){logLine('checkForUpdate',e);push('error',{message:String((e&&e.message)||e)})}return true});
    ipcMain.handle('hpf:installUpdate',()=>{try{autoUpdater.quitAndInstall()}catch(e){logLine('installUpdate',e)}return true});
  }catch(e){
    // electron-updater may be unavailable (e.g. running unpackaged); fail quietly rather than crash the app.
    logLine('updater-setup',e);
    ipcMain.handle('hpf:checkForUpdate',async()=>true);
    ipcMain.handle('hpf:installUpdate',()=>true);
  }
}
app.whenReady().then(()=>{create();setupUpdater();if(app.isPackaged)setTimeout(()=>{try{require('electron-updater').autoUpdater.checkForUpdates()}catch{}},4000)});
app.on('window-all-closed',()=>{if(process.platform!=='darwin')app.quit();});
