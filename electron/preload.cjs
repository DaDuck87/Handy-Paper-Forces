const{contextBridge,ipcRenderer}=require('electron');const i=(c,...a)=>ipcRenderer.invoke(c,...a);
contextBridge.exposeInMainWorld('hpf',{load:()=>i('hpf:load'),save:d=>i('hpf:save',d),pick:()=>i('hpf:pick'),use:(f,c,d)=>i('hpf:use',f,c,d),backups:()=>i('hpf:backups'),backupNow:d=>i('hpf:backupNow',d),pickBackup:()=>i('hpf:pickBackup'),readBackup:n=>i('hpf:readBackup',n),pdf:o=>i('hpf:pdf',o),log:m=>i('hpf:log',m),diagnostics:()=>i('hpf:diagnostics'),
  rev:()=>i('hpf:rev'),saveSync:d=>ipcRenderer.sendSync('hpf:saveSync',d),
  confirmSync:msg=>ipcRenderer.sendSync('hpf:confirmSync',msg),alertSync:msg=>ipcRenderer.sendSync('hpf:alertSync',msg),
  popout:o=>i('hpf:popout',o),mailto:o=>i('hpf:mailto',o),print:o=>i('hpf:print',o),
  fileAdd:o=>i('hpf:fileAdd',o),fileOpen:o=>i('hpf:fileOpen',o),fileShow:o=>i('hpf:fileShow',o),fileDelete:o=>i('hpf:fileDelete',o),
  openLink:url=>i('hpf:openLink',url),checkForUpdate:()=>i('hpf:checkForUpdate'),installUpdate:()=>i('hpf:installUpdate'),
  onUpdateStatus:cb=>{const h=(e,s)=>cb(s);ipcRenderer.on('hpf:updateStatus',h);return()=>ipcRenderer.removeListener('hpf:updateStatus',h)},
  onChanged:cb=>{const h=()=>cb();ipcRenderer.on('hpf:changed',h);return()=>ipcRenderer.removeListener('hpf:changed',h)},
  onMenu:cb=>{const h=(e,a)=>cb(a);ipcRenderer.on('hpf:menu',h);return()=>ipcRenderer.removeListener('hpf:menu',h)}});
