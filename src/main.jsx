import React,{useContext,useEffect,useMemo,useRef,useState}from'react';import{createRoot}from'react-dom/client';import{createPortal}from'react-dom';import'./style.css';

const B={name:'Handy Force LLC.',address:'1233 Bastow St., Holbrook, NY 11741',phone:'(631) 482-0153',email:'handyforceli@gmail.com'};
const DEFAULT_SHOP_HOURS={enabled:false,start:'08:00',end:'16:30',days:[false,true,true,true,true,true,false]};
const DEFAULT_ESTIMATOR_PARTS=[
  {group:'Panels',name:'H-1 Hollow ell',minEach:25,qtyPer:4,scalesBy:'Panels',note:''},
  {group:'Panels',name:'H-2 Clamp bar',minEach:6,qtyPer:6,scalesBy:'Panels',note:'Choose 4 / 6 per panel'},
  {group:'Panels',name:'H-12 Hollow T',minEach:5,qtyPer:1,scalesBy:'Panels',overSized:true,note:'Only counts if panel is over 144" (12\').'},
  {group:'Panels',name:'Screen',minEach:20,qtyPer:4,scalesBy:'Panels',note:'Choose 1 / 2 / 4 per panel'},
  {group:'Welding',name:'Frame welding',minEach:45,qtyPer:1,scalesBy:'Panels',note:''},
  {group:'Welding',name:'Bonding',minEach:15,qtyPer:1,scalesBy:'Panels',note:''},
  {group:'Welding',name:'Tacking',minEach:30,qtyPer:1,scalesBy:'Panels',note:''},
  {group:'Welding',name:'Details',minEach:30,qtyPer:1,scalesBy:'Panels',note:''},
  {group:'Steel',name:'P1000 Guide track',minEach:10,qtyPer:1,scalesBy:'Units',note:''},
  {group:'Steel',name:'P1000 Floor track',minEach:35,qtyPer:1,scalesBy:'Units',note:''},
  {group:'Steel',name:'P1001 Cross track',minEach:10,qtyPer:1,scalesBy:'Units',note:''},
  {group:'Structures',name:'H-58 3x3',minEach:20,qtyPer:8,scalesBy:'Structures',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Structures',name:'3x3 routing',minEach:35,qtyPer:4,scalesBy:'Structures',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Structures',name:'H-47 Telescoping tube',minEach:20,qtyPer:1,scalesBy:'Units',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Structures',name:'H-8 Guide track',minEach:20,qtyPer:3,scalesBy:'Structures',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Assembly',name:'PF Blickle wheel assy',minEach:5,qtyPer:2,scalesBy:'Units',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Assembly',name:'PF Guide wheel assy',minEach:10,qtyPer:3,scalesBy:'Units',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Assembly',name:'S-48 PF Hanger assy',minEach:10,qtyPer:2,scalesBy:'Units',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Assembly',name:'PF Floor assy',minEach:10,qtyPer:1,scalesBy:'Units',structuresOnly:true,style:'Perfect Fit System',note:'Only counts if Structures > 0'},
  {group:'Assembly',name:'Signature Blickle wheel assy',minEach:5,qtyPer:1,scalesBy:'Units',style:'Signature System',note:''},
  {group:'Assembly',name:'Signature Floor assy',minEach:5,qtyPer:1,scalesBy:'Units',style:'Signature System',note:''},
  {group:'Assembly',name:'S-3 Trolley assy',minEach:10,qtyPer:2,scalesBy:'Panels',style:'Transporter System',note:'Choose 1 / 2 / 3 / 4 per panel'},
].map((p,i)=>({id:'dp'+i,structuresOnly:false,overSized:false,style:'',...p}));
const DEFAULT_ESTIMATOR_STYLES=['Signature System','Perfect Fit System','Free Standing System','Transporter System','Signature Panel','Perfect Fit Panel'];
const ESTIMATOR_STYLE_RENAME={'Perfect Fit':'Perfect Fit System','Signature':'Signature System'};
const ESTIMATOR_GROUP_RENAME={'Panel Fabrication':{'H-1 Hollow ell':'Panels','H-2 Clamp bar':'Panels','H-12 Hollow T':'Panels','Screen':'Panels','Frame welding':'Welding','Bonding':'Welding','Tacking':'Welding','Details':'Welding'},'Steel Fabrication':{'*':'Steel'},'Perfect Fit Structure':{'*':'Structures'},'Assemblies':{'*':'Assembly'}};
function migrateEstimatorNames(n){
  const renamedGroup=c=>{const m=ESTIMATOR_GROUP_RENAME[c.group];if(!m)return c.group;return m[c.name]||m['*']||c.group};
  let changed=false;
  n.estimatorComponents=(n.estimatorComponents||[]).map(c=>{
    const group=ESTIMATOR_GROUP_RENAME[c.group]?renamedGroup(c):c.group;
    const style=ESTIMATOR_STYLE_RENAME[c.style]||c.style;
    if(group===c.group&&style===c.style)return c;
    changed=true;return{...c,group,style};
  });
  if((n.estimatorStyles||[]).some(s=>ESTIMATOR_STYLE_RENAME[s])){n.estimatorStyles=n.estimatorStyles.map(s=>ESTIMATOR_STYLE_RENAME[s]||s);changed=true}
  if(n.estimatorTemplates&&Object.keys(n.estimatorTemplates).some(k=>ESTIMATOR_STYLE_RENAME[k])){
    const nt={};Object.entries(n.estimatorTemplates).forEach(([k,v])=>{nt[ESTIMATOR_STYLE_RENAME[k]||k]=v});n.estimatorTemplates=nt;
  }
  DEFAULT_ESTIMATOR_STYLES.forEach(s=>{if(n.estimatorStyles&&!n.estimatorStyles.includes(s))n.estimatorStyles=[...n.estimatorStyles,s]});
  return n;
}
const CO={...B,taxPct:25,laborRate1:85,laborRate2:50,mileageRate:0.7,logo:'',payInstructions:'',payQr:'',payLinkEnabled:false,payLinkUrl:'',shopHours:DEFAULT_SHOP_HOURS};const Co=React.createContext(CO);
const BETA=typeof __BETA__!=='undefined'?__BETA__:'BETA';
const NAV={restore:false,pm:'projects',pid:'',inv:'stock',fin:'overview'};
const POP=new URLSearchParams(window.location.search).get('popout')==='gantt';if(!POP)document.title=`Handy Paper Forces — ${BETA}`;let CURRENT_USER=null;
const api=window.hpf||{rev:async()=>{try{const d=JSON.parse(localStorage.getItem('hpf_v5_data')||'null');return d?(d.rev||0):0}catch{return 0}},load:async()=>({data:JSON.parse(localStorage.getItem('hpf_v5_data')||'null'),folder:'Browser storage (preview only)'}),save:async d=>{localStorage.setItem('hpf_v5_data',JSON.stringify(d))},pick:async()=>{hpfAlert('Changing the storage folder works in the Windows app.');return null},use:async()=>null,backups:async()=>({folder:'n/a',files:[]}),backupNow:async()=>({folder:'n/a',files:[]}),pickBackup:async()=>null,readBackup:async()=>null,pdf:async()=>{window.print();return ''},mailto:async o=>{window.location.href=`mailto:${encodeURIComponent(o.to||'')}?subject=${encodeURIComponent(o.subject||'')}&body=${encodeURIComponent(o.body||'')}`},print:async()=>{window.print();return true},openLink:async url=>{if(/^https?:\/\//i.test(url||''))window.open(url,'_blank','noopener');return true},checkForUpdate:async()=>{hpfAlert('Checking for updates only works in the installed Windows app.');return true},installUpdate:async()=>true,onUpdateStatus:()=>()=>{}};
const hpfConfirm=(window.hpf&&window.hpf.confirmSync)?m=>window.hpf.confirmSync(String(m)):m=>window.confirm(m);
const hpfAlert=(window.hpf&&window.hpf.alertSync)?m=>{window.hpf.alertSync(String(m));return undefined}:m=>window.alert(m);
const THEME_KEY='hpf_theme',getTheme=()=>localStorage.getItem(THEME_KEY)||'system';
const applyTheme=m=>{const dark=m==='dark'||(m==='system'&&window.matchMedia('(prefers-color-scheme: dark)').matches);document.documentElement.dataset.theme=dark?'dark':'light'};
applyTheme(getTheme());window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change',()=>applyTheme(getTheme()));
function ThemePick(){const[m,setM]=useState(getTheme());return <select aria-label="Theme" value={m} onChange={e=>{setM(e.target.value);localStorage.setItem(THEME_KEY,e.target.value);applyTheme(e.target.value)}}><option value="system">System theme</option><option value="light">Light</option><option value="dark">Dark</option></select>}
const enc=new TextEncoder();
async function hashPw(pw,salt){const k=await crypto.subtle.importKey('raw',enc.encode(pw),'PBKDF2',false,['deriveBits']);const b=await crypto.subtle.deriveBits({name:'PBKDF2',salt:enc.encode(salt),iterations:150000,hash:'SHA-256'},k,256);return[...new Uint8Array(b)].map(x=>x.toString(16).padStart(2,'0')).join('')}
async function makeUser(name,username,role,pw){const salt=crypto.randomUUID();return{id:crypto.randomUUID(),name,username:username.trim().toLowerCase(),role,salt,hash:await hashPw(pw,salt)}}
const readImage=(file,max)=>new Promise(res=>{const r=new FileReader();r.onload=()=>{const img=new Image();img.onload=()=>{const k=Math.min(1,max/Math.max(img.width,img.height)),c=document.createElement('canvas');c.width=Math.round(img.width*k);c.height=Math.round(img.height*k);c.getContext('2d').drawImage(img,0,0,c.width,c.height);res(c.toDataURL(max<=500?'image/png':'image/jpeg',0.8))};img.src=r.result};r.readAsDataURL(file)});
async function makeRecovery(){const al='ABCDEFGHJKMNPQRSTUVWXYZ23456789',raw=[...crypto.getRandomValues(new Uint8Array(16))].map(x=>al[x%al.length]).join(''),salt=crypto.randomUUID();return{key:raw.match(/.{4}/g).join('-'),rec:{salt,hash:await hashPw(raw,salt)}}}
const fd=iso=>/^\d{4}-\d{2}-\d{2}/.test(iso||'')?`${iso.slice(5,7)}/${iso.slice(8,10)}/${iso.slice(0,4)}`:(iso||'');
const addMonths=(iso,n)=>{const t=new Date(iso+'T00:00:00');t.setMonth(t.getMonth()+Number(n));return ymd(t)};
const COLS=['docs','expenses','employees','payroll','workOrders','clients','trash','users','priceList','mileage','timeEntries','recurring','activity','projects','purchaseOrders','rfqs','rfis','suppliers','parts','boms','invTx','reservations','tasks'];
function mergeData(base,mine,theirs){
  const o={...theirs};
  COLS.forEach(k=>{const b=base[k]||[],m=mine[k]||[],t=theirs[k]||[],bm=new Map(b.map(x=>[x.id,JSON.stringify(x)])),mm=new Set(m.map(x=>x.id)),out=new Map(t.map(x=>[x.id,x]));
    m.forEach(x=>{if(bm.get(x.id)!==JSON.stringify(x))out.set(x.id,x)});b.forEach(x=>{if(!mm.has(x.id))out.delete(x.id)});
    o[k]=[...new Set([...m.map(x=>x.id),...t.map(x=>x.id)])].filter(id=>out.has(id)).map(id=>out.get(id))});
  if(JSON.stringify(mine.company)!==JSON.stringify(base.company))o.company=mine.company;
  if(mine.recovery&&JSON.stringify(mine.recovery)!==JSON.stringify(base.recovery))o.recovery=mine.recovery;
  return o;
}
function runRecurring(d){let made=0;const t=today();d.recurring=d.recurring.map(r=>{if(!r.active)return r;let n=r.next,g=0;
  while(n<=t&&g++<24){const inv={...blank('Invoice',d.docs,d.company),number:next('Invoice',d.docs),date:n,customer:{...r.customer},job:r.job,items:r.items.map(x=>({...x,id:uid()})),tax:r.tax,notes:r.notes,terms:r.terms,recurringId:r.id};d.docs=[inv,...d.docs];made++;n=addMonths(n,r.every)}
  return{...r,next:n}});return made}
const MON=['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];
const lastMonths=(p,n=6)=>{const[y,m]=p.split('-').map(Number);return Array.from({length:n},(_,i)=>{const d=new Date(y,m-1-(n-1-i),1);return d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')})};
const payOf=(pay,m,k='gross')=>pay.filter(x=>(x.date||'').startsWith(m)).reduce((a,x)=>a+(+x[k]||0),0);
const CC=['var(--c0)','var(--c1)','var(--c2)','var(--c3)'];
const niceMax=v=>{const p=Math.pow(10,Math.floor(Math.log10(v||1))),f=v/p;return(f<=1?1:f<=2?2:f<=5?5:10)*p};
const usd0=n=>'$'+Math.round(n).toLocaleString('en-US');
const ymd=d=>d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0');
const addDays=(iso,n)=>{const t=new Date(iso+'T00:00:00');t.setDate(t.getDate()+n);return ymd(t)};
const daysOver=d=>Math.floor((new Date(today()+'T00:00:00')-new Date((d.due||addDays(d.date,30))+'T00:00:00'))/864e5);
const isOver=d=>d.type==='Invoice'&&sum(d).balance>0&&daysOver(d)>0;
const Overdue=({d})=>isOver(d)?<span className="badge">{daysOver(d)}d overdue</span>:null;
const csv=(name,rows)=>{const q=v=>`"${String(v??'').replace(/"/g,'""')}"`;const blob=new Blob(['\ufeff'+rows.map(r=>r.map(q).join(',')).join('\r\n')],{type:'text/csv'});const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=name;a.click();URL.revokeObjectURL(a.href)};
const WO_STATUS=['New','Scheduled','In Progress','On Hold','Completed','Cancelled'];
function nextWO(list){const p='WO:'+prefix();let h=0;list.forEach(w=>{if(String(w.number||'').startsWith(p))h=Math.max(h,Number(String(w.number).slice(p.length))||0)});return p+String(h+1).padStart(3,'0')}
const woFromEstimate=(est,list)=>{
  const work=est.items.filter(x=>x.category!=='Material'&&x.description),mats=est.items.filter(x=>x.category==='Material'&&x.description);
  return{...blankWO(list),estimateNumber:est.number,customer:{...est.customer},projectId:est.projectId||'',job:est.job,description:`Work per Estimate #${est.number}.`,
    tasks:work.map(x=>({id:crypto.randomUUID(),text:x.description,done:false})),materials:mats.map(x=>`${x.qty} × ${x.description}`).join('\n')};
};
const vendorKey=n=>(n||'').trim().toLowerCase();
const addVendor=(v,list)=>{const n=(v.name||'').trim();if(!n||list.some(x=>vendorKey(x.name)===vendorKey(n)))return list;return[{id:crypto.randomUUID(),code:'',name:n,contact:v.contact||'',email:v.email||'',phone:v.phone||'',address:v.address||'',terms:'Net 30',leadDays:'',approved:true,quality:'',notes:'',created:today()},...list]};
const asCust=c=>({name:c.name,company:c.company||'',contact:c.contact||'',address:c.address||'',phone:c.phone||'',email:c.email||''});
const CustHead=({c})=><><b>{c.company||c.name||'—'}</b>{c.company&&c.name&&c.name!==c.company&&<div>{c.name}</div>}{c.contact&&<div>Attn: {c.contact}</div>}</>;
const addClient=(c,list)=>{const n=(c.name||c.company||c.contact||'').trim();if(!n||list.some(x=>x.name.trim().toLowerCase()===n.toLowerCase()))return list;return[{id:crypto.randomUUID(),name:n,company:c.company||'',contact:c.contact||'',address:c.address||'',phone:c.phone||'',email:c.email||'',notes:'',created:today()},...list]};
const blankEmp=()=>({id:crypto.randomUUID(),name:'',phone:'',email:'',address:'',position:'',type:'Hourly',rate:'',costRate:'',hired:today(),emName:'',emPhone:'',notes:''});
const termsFor=d=>d.type==='Estimate'?'Payment is due by the date on the Invoice.':(d.due?`Payment is due by ${fd(d.due)}.`:'Payment is due upon receipt.');
const blankWO=list=>({id:crypto.randomUUID(),number:nextWO(list),date:today(),scheduled:'',status:'New',priority:'Normal',assignedTo:'',customer:{name:'',address:'',phone:'',email:''},job:'',description:'',tasks:[],materials:'',estHours:'',notes:''});
const TAX={'No Tax':0,'NYS Tax':4,'Suffolk Tax':4.75,'NYS + Suffolk Taxes':8.75};
const METHODS=['Cash','Check','Credit / Debit Card','Zelle','Venmo','PayPal','Bank Transfer / ACH','Other'];
const CATS=['Materials','Tools & Equipment','Fuel & Vehicle','Vehicle Repairs','Subcontractors','Permits','Dump / Disposal Fees','Office Supplies','Phone & Internet','Insurance','Advertising','Software & Subscriptions','Professional Services','Meals','Other'];
const LINE_CATS=['Labor / Service','Material','Expense'];
const DK='hpf_v4_docs',EK='hpf_v4_expenses';
const uid=()=>crypto.randomUUID();
const today=()=>{const d=new Date();return`${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`};
const money=n=>new Intl.NumberFormat('en-US',{style:'currency',currency:'USD'}).format(Number(n)||0);
const load=k=>{try{return JSON.parse(localStorage.getItem(k)||'[]')}catch{return[]}};
const store=(k,v)=>localStorage.setItem(k,JSON.stringify(v));
const prefix=()=>{const d=new Date();return String(d.getFullYear()).slice(-2)+String(d.getMonth()+1).padStart(2,'0')};

function next(type,docs){
  const p=(type==='Estimate'?'EST:':'')+prefix();let h=0;
  docs.forEach(d=>{if(d.type===type&&String(d.number||'').startsWith(p))h=Math.max(h,Number(String(d.number).slice(p.length))||0)});
  return p+String(h+1).padStart(3,'0');
}
function blank(type,docs,co={}){
  return{id:uid(),type,number:next(type,docs),date:today(),due:'',status:'Draft',customer:{name:'',address:'',phone:'',email:''},job:'',
    items:[{id:uid(),category:'Labor / Service',description:'',qty:1,rate:0}],tax:'No Tax',payments:[],
    notes:`Thank you for choosing ${co.name||'Handy Force LLC.'}`,terms:'Payment is due upon receipt.'};
}
function sum(d){
  const sub=d.items.reduce((a,x)=>a+(+x.qty||0)*(+x.rate||0),0);
  const rate=TAX[String(d.tax).replace(/ \(.*\)$/,'')]||0;
  const tax=sub*rate/100,total=sub+tax,paid=(d.payments||[]).reduce((a,x)=>a+(+x.amount||0),0);
  return{sub,rate,tax,total,paid,balance:Math.max(total-paid,0)};
}
const lineOptions=c=>[...new Set([...LINE_CATS,c])];

const Logo=()=><span className="logo">✓</span>;
function GlobalSearch({clients,docs,projects,parts,workOrders,goSearch}){
  const[q,setQ]=useState(''),[open,setOpen]=useState(false),ref=useRef(null);
  useEffect(()=>{const h=e=>{if(ref.current&&!ref.current.contains(e.target))setOpen(false)};window.addEventListener('mousedown',h);return()=>window.removeEventListener('mousedown',h)},[]);
  const results=useMemo(()=>{
    const s=q.trim().toLowerCase();if(s.length<2)return[];
    const hit=(...vals)=>vals.some(v=>String(v||'').toLowerCase().includes(s)),out=[];
    (clients||[]).forEach(c=>{if(hit(c.company,c.name,c.contact,c.email,c.phone))out.push({type:'Client',id:c.id,label:c.company||c.name||'(unnamed client)',sub:c.contact||c.email||''})});
    (projects||[]).forEach(p=>{if(hit(p.number,p.name,p.client&&p.client.name,p.address))out.push({type:'Project',id:p.id,label:`${p.number} — ${p.name||'(unnamed project)'}`,sub:(p.client&&p.client.name)||''})});
    (docs||[]).forEach(d=>{if(hit(d.number,d.job,d.customer&&d.customer.name))out.push({type:d.type,id:d.id,label:`${d.type} #${d.number}`,sub:(d.customer&&d.customer.name)||d.job||''})});
    (workOrders||[]).forEach(w=>{if(hit(w.number,w.job,w.customer&&w.customer.name,w.description))out.push({type:'WorkOrder',id:w.id,label:`Work Order #${w.number}`,sub:(w.customer&&w.customer.name)||w.job||''})});
    (parts||[]).forEach(p=>{if(hit(p.number,p.desc,p.category))out.push({type:'Part',id:p.id,label:`${p.number} — ${p.desc||''}`,sub:p.category||''})});
    return out.slice(0,20);
  },[q,clients,docs,projects,parts,workOrders]);
  const pick=r=>{goSearch(r);setQ('');setOpen(false)};
  return <div className="gsearch" ref={ref}>
    <input placeholder="Find anything (clients, docs, projects, parts)…" value={q} onChange={e=>{setQ(e.target.value);setOpen(true)}} onFocus={()=>setOpen(true)}/>
    {open&&q.trim().length>=2&&<div className="gsearchResults">
      {results.length?results.map(r=><div key={r.type+r.id} className="gsearchRow" onMouseDown={e=>{e.preventDefault();pick(r)}}><b>{r.label}</b><small>{r.type}{r.sub?` · ${r.sub}`:''}</small></div>)
        :<div className="gsearchRow gsearchEmpty">No matches.</div>}
    </div>}
  </div>;
}
function Header({go,user,logout,isOwner,canBack,onBack,clients,docs,projects,parts,workOrders,goSearch}){const B=useContext(Co);return <header><div className="brand" onClick={()=>go('home')}>{B.logo?<img className="hlogo" src={B.logo} alt=""/>:<Logo/>}<div><b>Handy Paper Forces <span className="beta">{BETA}</span></b><small>{B.name.toUpperCase()}</small></div></div><button className="backbtn" disabled={!canBack} onClick={onBack} title="Back to the last page you were on (Alt+Left)">← Back</button><nav><button onClick={()=>go('home')}>Dashboard</button><button onClick={()=>go('pm')}>Project Management</button><button onClick={()=>go('workorders')}>Work Orders</button><button onClick={()=>go('inv')}>Inventory</button><button onClick={()=>go('estimator')}>Time Estimator</button><button onClick={()=>go('docs')}>Documents</button><button onClick={()=>go('clients')}>Clients</button>{isOwner&&<button onClick={()=>go('employees')}>Employees</button>}<button onClick={()=>go('finance')}>Financial Tracking</button></nav><GlobalSearch clients={clients} docs={docs} projects={projects} parts={parts} workOrders={workOrders} goSearch={goSearch}/><div className="who"><span>{user.name}</span><button onClick={logout}>Sign out</button></div></header>}
const DIRTY={v:false},LEAVE='You have unsaved changes. Leave without saving?';
function useGuard(draft,onSave,onClose){
  const o=useRef(null),id=draft?draft.id:null;
  useEffect(()=>{o.current=draft?JSON.stringify(draft):null},[id]);
  const dirty=!!draft&&o.current!==null&&JSON.stringify(draft)!==o.current;
  useEffect(()=>{DIRTY.v=dirty;return()=>{DIRTY.v=false}},[dirty]);
  const cancel=()=>{if(dirty&&!hpfConfirm(LEAVE))return;DIRTY.v=false;onClose()};
  const ref=useRef();ref.current={onSave,cancel};
  useEffect(()=>{if(!draft)return;const k=e=>{if(e.key==='Escape'){e.preventDefault();ref.current.cancel()}else if(!window.hpf&&(e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='s'){e.preventDefault();ref.current.onSave()}};window.addEventListener('keydown',k);return()=>window.removeEventListener('keydown',k)},[!!draft]);
  return cancel;
}
function parseCsv2(t){t=String(t).replace(/^﻿/,'');const first=t.split(/\r?\n/)[0]||'',D=(first.match(/\t/g)||[]).length>(first.match(/,/g)||[]).length?'\t':(first.match(/;/g)||[]).length>(first.match(/,/g)||[]).length?';':',';
  const rows=[];let r=[],f='',q=false;for(let i=0;i<t.length;i++){const c=t[i];if(q){if(c==='"'){if(t[i+1]==='"'){f+='"';i++}else q=false}else f+=c}else if(c==='"')q=true;else if(c===D){r.push(f);f=''}else if(c==='\n'||c==='\r'){if(c==='\r'&&t[i+1]==='\n')i++;r.push(f);f='';rows.push(r);r=[]}else f+=c}
  if(f!==''||r.length){r.push(f);rows.push(r)}return rows.filter(x=>x.some(y=>y.trim()))}
function csvRecords(text,fields){const rows=parseCsv2(text);if(rows.length<2)return[];const norm=h=>h.toLowerCase().replace(/[^a-z0-9]/g,''),head=rows[0].map(norm),col={};
  Object.entries(fields).forEach(([k,al])=>{const i=head.findIndex(h=>al.includes(h));if(i>=0)col[k]=i});
  return rows.slice(1).map(r=>{const o={};Object.entries(col).forEach(([k,i])=>{o[k]=(r[i]||'').trim()});return o})}
const csvDate=v=>{const m=/^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(v||'');return m?`${m[3]}-${m[1].padStart(2,'0')}-${m[2].padStart(2,'0')}`:/^\d{4}-\d{2}-\d{2}$/.test(v||'')?v:''};
const csvQ=v=>`"${String(v).replace(/"/g,'""')}"`;
function CsvImport({fields,template,fname,onRecords}){
  const ref=useRef(null);
  const pick=e=>{const f=e.target.files[0];e.target.value='';if(!f)return;const r=new FileReader();r.onload=()=>{const recs=csvRecords(String(r.result),fields);if(!recs.length)return hpfAlert('No rows found. The first row must be column headings (see the CSV template), followed by one row per record.');onRecords(recs)};r.readAsText(f)};
  const dl=()=>{const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([template],{type:'text/csv'}));a.download=fname;a.click();setTimeout(()=>URL.revokeObjectURL(a.href),2000)};
  return <><input ref={ref} type="file" accept=".csv,.txt,text/csv" style={{display:'none'}} onChange={pick}/><button onClick={()=>ref.current.click()}>Import CSV</button><button onClick={dl}>CSV template</button></>;
}
const CLIENT_FIELDS={company:['company','companyname','business'],contact:['contact','contactname'],name:['name','clientname','billedas','nameshownondocuments'],phone:['phone','contactphone','phonenumber','mobile','tel'],email:['email','contactemail','emailaddress'],address:['address','billingaddress','mailingaddress','billingmailingaddress'],notes:['notes','note']};
const EMP_FIELDS={name:['name','employee','employeename','fullname'],phone:['phone','contactphone','phonenumber','mobile'],email:['email','contactemail','emailaddress'],address:['address','homeaddress'],position:['position','title','jobtitle','role'],hired:['hired','hiredate','startdate'],type:['type','paytype'],rate:['rate','payrate','hourlyrate','wage'],emName:['emergencycontactname','emergencycontact','emname'],emPhone:['emergencycontactphone','emphone','emergencyphone'],notes:['notes','note']};
const escH=x=>String(x==null?'':x).replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
function statementOf(c,list,B){
  const rows=list.filter(d=>d.type==='Invoice'&&sum(d).balance>0).sort((a,b)=>a.date<b.date?-1:1),tot=rows.reduce((a,d)=>a+sum(d).balance,0);
  const html=`<div style="font:14px Segoe UI,Arial,sans-serif;color:#111"><div style="display:flex;justify-content:space-between;border-bottom:4px solid #FF5910;padding-bottom:14px"><div><h1 style="margin:0;color:#0038A8">${escH(B.name)}</h1><div style="font-size:12px;color:#555">${escH(B.address)}<br>${escH(B.phone)} · ${escH(B.email)}</div></div><div style="text-align:right"><h2 style="margin:0">STATEMENT</h2><div style="font-size:12px">As of ${fd(today())}</div></div></div>
  <p style="margin:22px 0 4px;font-size:11px;color:#555">STATEMENT FOR</p><b>${escH(c.company||c.name)}</b>${c.contact?`<br>Attn: ${escH(c.contact)}`:''}<div style="white-space:pre-line">${escH(c.address)}</div>
  <table style="width:100%;border-collapse:collapse;margin-top:22px;font-size:13px"><thead><tr style="text-align:left;border-bottom:2px solid #333"><th>Invoice</th><th>Date</th><th>Due</th><th style="text-align:right">Total</th><th style="text-align:right">Paid</th><th style="text-align:right">Balance due</th></tr></thead><tbody>${rows.map(d=>{const s=sum(d),dd=d.due||addDays(d.date,30);return `<tr style="border-bottom:1px solid #ddd"><td>#${escH(d.number)}</td><td>${fd(d.date)}</td><td>${fd(dd)}${daysOver(d)>0?` <b style="color:#c0392b">(${daysOver(d)} days overdue)</b>`:''}</td><td style="text-align:right">${money(s.total)}</td><td style="text-align:right">${money(s.paid)}</td><td style="text-align:right">${money(s.balance)}</td></tr>`}).join('')}</tbody></table>
  ${rows.length?`<h2 style="text-align:right;margin-top:18px">Total due: ${money(tot)}</h2>`:'<p>No open invoices. Thank you!</p>'}</div>`;
  const text=`Hello${c.contact?' '+c.contact:''},\n\nThis is a statement of open invoices for ${c.company||c.name} as of ${fd(today())}:\n\n${rows.map(d=>{const dd=d.due||addDays(d.date,30);return `Invoice #${d.number} (due ${fd(dd)}): ${money(sum(d).balance)}`}).join('\n')}\n\nTotal due: ${money(tot)}\n\nThank you,\n${B.name}\n${B.phone}`.slice(0,1700);
  return{html,text,n:rows.length,tot}}
function KV({rows}){const r=rows.filter(x=>x[1]);return r.length?<dl className="kv">{r.map(([k,val])=><React.Fragment key={k}><dt>{k}</dt><dd>{val}</dd></React.Fragment>)}</dl>:<p className="caption">Nothing on file yet. Click Edit to add details.</p>}
function Field({label,children}){return <label className="field"><span>{label}</span>{children}</label>}
function Metric({value,label}){return <div className="metric"><b>{value}</b><span>{label}</span></div>}

function App(){
  const[data,setData]=useState(null),[folder,setFolder]=useState(''),[user,setUser]=useState(null),[page,setPageRaw]=useState('home'),[current,setCurrent]=useState(null),[curWO,setCurWO]=useState(null),[clientSeed,setClientSeed]=useState(null),[viewReq,setViewReq]=useState(null),[empSeed,setEmpSeed]=useState(null),[projSeed,setProjSeed]=useState(null),[finAsk,setFinAsk]=useState(null),[invAsk,setInvAsk]=useState(null),[pmAct,setPmAct]=useState(null),[pmReq,setPmReq]=useState(null),[invReq,setInvReq]=useState(null),ref=useRef(null),sync=useRef({base:null,rev:0,latest:null,timer:null,q:Promise.resolve()});
  ref.current=data;
  const hist=useRef([]),snap=useRef({}),[pv,setPv]=useState(null);snap.current={page,current,curWO};
  const setPage=pg=>{const c=snap.current;if(pg!==c.page&&DIRTY.v){if(!hpfConfirm(LEAVE))return;DIRTY.v=false}if(pg!==c.page){hist.current.push(c);if(hist.current.length>60)hist.current.shift()}setPageRaw(pg)};
  const goBack=()=>{if(!hist.current.length)return;if(DIRTY.v){if(!hpfConfirm(LEAVE))return;DIRTY.v=false}const h=hist.current.pop();NAV.restore=true;setCurrent(h.current);setCurWO(h.curWO);setPageRaw(h.page)};
  useEffect(()=>{NAV.restore=false},[page]);
  const[xa,setXa]=useState(false);
  const openPreview=(sel,title)=>{setXa(true);setTimeout(()=>{const el=document.querySelector(sel);setXa(false);if(!el){hpfAlert('Nothing to preview on this page.');return}const c=el.cloneNode(true);
    c.querySelectorAll('button,.adds,.tabs,.quick,nav,.bar .actions,.bar select,.ppv-root').forEach(x=>x.remove());
    c.querySelectorAll('details').forEach(x=>x.setAttribute('open',''));
    c.querySelectorAll('input,select,textarea').forEach(x=>{const sp=document.createElement('span');sp.textContent=x.tagName==='SELECT'?((x.options[x.selectedIndex]||{}).text||''):x.type==='checkbox'?(x.checked?'☑':'☐'):(x.value||'');x.replaceWith(sp)});
    setPv({html:c.outerHTML,title:title||'Print preview'})},160)};
  useEffect(()=>{const h=e=>{const d=e.detail||{};if(d.html){setPv({html:d.html,title:d.title||'Print preview'});return}openPreview(d.sel||'main',d.title)};window.addEventListener('hpf-preview',h);return()=>window.removeEventListener('hpf-preview',h)});
  useEffect(()=>{const k=e=>{if(e.altKey&&e.key==='ArrowLeft'&&mref.current){e.preventDefault();mref.current('back')}};window.addEventListener('keydown',k);return()=>window.removeEventListener('keydown',k)},[]);
  const mref=useRef(null),flushRef=useRef(null);
  useEffect(()=>{const fl=()=>{const S=sync.current;if(S.latest&&api.saveSync){try{api.saveSync({...S.latest,rev:S.rev+1})}catch{}S.latest=null}};const vis=()=>{const S=sync.current;if(document.visibilityState==='hidden'&&S.latest){clearTimeout(S.timer);S.timer=null;if(flushRef.current)flushRef.current()}};window.addEventListener('beforeunload',fl);document.addEventListener('visibilitychange',vis);return()=>{window.removeEventListener('beforeunload',fl);document.removeEventListener('visibilitychange',vis)}},[]);
  useEffect(()=>{const off=api.onMenu&&api.onMenu(a=>{if(mref.current)mref.current(a)});return()=>off&&off()},[]);
  useEffect(()=>{document.body.classList.toggle('rail',!!user&&!POP);CURRENT_USER=user},[user]);
  useEffect(()=>{document.body.classList.toggle('swap',!POP&&['pm','inv','finance'].includes(page))},[page]);
  useEffect(()=>{if(!user)return;let t;const reset=()=>{clearTimeout(t);const m=+localStorage.getItem('hpf_lock')||0;if(m)t=setTimeout(()=>setUser(null),m*60000)},ev=['mousemove','keydown','click'];ev.forEach(e=>window.addEventListener(e,reset));reset();return()=>{clearTimeout(t);ev.forEach(e=>window.removeEventListener(e,reset))}},[user]);
  const norm=d=>{const n={docs:[],expenses:[],employees:[],payroll:[],users:[],workOrders:[],clients:[],trash:[],priceList:[],mileage:[],timeEntries:[],recurring:[],activity:[],projects:[],purchaseOrders:[],rfqs:[],rfis:[],suppliers:[],parts:[],boms:[],invTx:[],reservations:[],tasks:[],taskTemplates:[],estimates:[],estimatorComponents:[],estimatorStyles:[],estimatorTemplates:{},...d,company:{...CO,...((d||{}).company||{})}};n.docs=n.docs.map(x=>x.type==='Estimate'&&x.status==='Accepted'?{...x,status:'Approved'}:x);n.parts=n.parts.map(x=>x.make==='Make'?{...x,make:'House'}:x);if(!n.estimatorComponents.length)n.estimatorComponents=DEFAULT_ESTIMATOR_PARTS;if(!n.estimatorStyles.length)n.estimatorStyles=DEFAULT_ESTIMATOR_STYLES;migrateEstimatorNames(n);return n};
  const applyData=(d,f)=>{setData(norm(d));sync.current.base=norm(d);sync.current.rev=(d&&d.rev)||0;if(f)setFolder(f)};
  useEffect(()=>{
    (async()=>{const r=await api.load();let d=r.data;if(!d){d={docs:load(DK),expenses:load(EK)};await api.save(norm(d))}const d0=norm(d);d0.trash=d0.trash.filter(t=>Date.now()-t.at<30*864e5);const made=runRecurring(d0);if(made){d0.rev=(d0.rev||0)+1;await api.save(d0);hpfAlert(`${made} recurring invoice(s) were created as drafts.`)}if(!d0.clients.length){let cl=[];[...d0.docs,...d0.workOrders].forEach(x=>{cl=addClient(x.customer,cl)});if(cl.length){d0.clients=cl;await api.save(d0)}}sync.current.base=d0;sync.current.rev=d0.rev||0;if(!d0.suppliers.length){let sp=[];d0.purchaseOrders.forEach(o=>{sp=addVendor(o.vendor,sp)});d0.expenses.forEach(e=>{if(e.vendor)sp=addVendor({name:e.vendor},sp)});if(sp.length){d0.suppliers=sp;await api.save(d0)}}
      applyData(d0,r.folder);
      if(POP){try{const qp=new URLSearchParams(window.location.search),aid=qp.get('authId'),ah=qp.get('authH'),u=aid&&ah&&d0.users.find(x=>x.id===aid&&x.hash.slice(0,16)===ah);if(u)setUser(u)}catch{}}else try{const rm=JSON.parse(localStorage.getItem('hpf_remember')||'null');const u=rm&&rm.until>Date.now()&&d0.users.find(x=>x.id===rm.id&&x.hash.slice(0,16)===rm.h);if(u)setUser(u);else localStorage.removeItem('hpf_remember')}catch{}})();
    const f=async()=>{const S=sync.current;if(S.latest||S.timer)return;if(api.rev){const rv=await api.rev();if(rv===S.rev)return}const r=await api.load();if(r.data&&(r.data.rev||0)!==S.rev){const nd=norm(r.data);S.base=nd;S.rev=r.data.rev||0;setData(nd)}};
    window.addEventListener('focus',f);const off=api.onChanged&&api.onChanged(f);return()=>{window.removeEventListener('focus',f);off&&off()};
  },[]);
  if(!data)return <main>Loading…</main>;
  const persist=n=>{const S=sync.current;S.latest=n;if(!S.timer)S.timer=setTimeout(()=>{S.timer=null;flushSave()},120)};
  const flushSave=()=>{const S=sync.current;S.q=S.q.then(async()=>{const n=S.latest;if(!n)return;S.latest=null;let out=n,fr;
    if(api.rev){fr=await api.rev();if(fr!==S.rev){const r=await api.load();if(r.data){out=mergeData(S.base,n,norm(r.data));setData(out);fr=r.data.rev||0}}}
    else{const r=await api.load();fr=(r.data&&r.data.rev)||0;if(r.data&&fr!==S.rev){out=mergeData(S.base,n,norm(r.data));setData(out)}}
    out={...out,rev:fr+1};await api.save(out);S.base=out;S.rev=out.rev}).catch(()=>{})};
  flushRef.current=flushSave;
  const update=p=>setData(d=>{const n={...d,...p};persist(n);return n});
  const{docs,expenses,employees,payroll,company,users,workOrders,clients,trash,priceList,mileage,timeEntries,recurring,activity,projects,purchaseOrders,rfqs,rfis,suppliers,parts,boms,invTx,reservations,tasks}=data;
  ensureRates(timeEntries,{docs,workOrders},company);
  if(!user)return <Co.Provider value={company}><Auth users={users} recovery={data.recovery} onLogin={setUser} onCreate={async(u,rec)=>{update({users:[u],recovery:rec});setUser(u)}} onReset={async(id,salt,hash)=>update({users:users.map(u=>u.id===id?{...u,salt,hash}:u)})}/></Co.Provider>;
  const isOwner=user.role==='Owner',logout=()=>{localStorage.removeItem('hpf_remember');hist.current=[];setUser(null);setPageRaw('home')};
  const saveDocs=a=>update({docs:a}),saveExpenses=a=>update({expenses:a});
  const open=d=>{setCurrent(d);setPage('edit')};
  const save=d=>{
    let doc=d;const prev=docs.find(x=>x.id===d.id),exists=!!prev;
    if(!exists&&docs.some(x=>x.type===d.type&&x.number===d.number))doc={...d,number:next(d.type,docs)};
    doc={...doc,terms:termsFor(doc)};
    let wos=workOrders;
    if(doc.type==='Estimate'&&doc.status==='Approved'&&!doc.workOrderNumber){const wo=woFromEstimate(doc,workOrders);doc={...doc,workOrderNumber:wo.number};wos=[wo,...workOrders]}
    let exps=expenses;
    if(prev){
      const prevLinked=new Map((prev.items||[]).filter(x=>x.linkedExpenseId).map(x=>[x.linkedExpenseId,x])),newLinked=new Map((doc.items||[]).filter(x=>x.linkedExpenseId).map(x=>[x.linkedExpenseId,x]));
      if(prevLinked.size)exps=expenses.map(e=>{
        if(!prevLinked.has(e.id))return e;
        const nl=newLinked.get(e.id);
        if(!nl)return{...e,billedToInvoice:false,billedPrice:undefined};
        if(Number(nl.rate)!==Number(prevLinked.get(e.id).rate))return{...e,billedPrice:Number(nl.rate)||0};
        return e;
      });
    }
    update({docs:exists?docs.map(x=>x.id===doc.id?doc:x):[doc,...docs],workOrders:wos,expenses:exps,clients:addClient(doc.customer,clients),...log(`Saved ${doc.type} #${doc.number}`)});setCurrent(doc);
  };
  const convert=est=>{
    const inv={...structuredClone(est),id:uid(),type:'Invoice',number:next('Invoice',docs),status:'Draft',date:today(),due:'',payments:[],
      sourceEstimateNumber:est.number,items:est.items.map(x=>({...x,id:uid()}))};
    saveDocs([inv,{...est,status:'Converted'},...docs.filter(x=>x.id!==est.id)]);open(inv);
  };
  const removeDoc=d=>{
    if(!hpfConfirm(`Delete ${d.type} #${d.number}? This cannot be undone.`))return;
    update({docs:docs.filter(x=>x.id!==d.id),expenses:expenses.map(e=>e.invoiceId===d.id?{...e,invoiceId:'',billedToInvoice:false,billedPrice:undefined}:e),...trashIt('doc',d,`${d.type} #${d.number}`),...log(`Deleted ${d.type} #${d.number}`)});
  };
  const openWO=w=>{setCurWO(w);setPage('woedit')};
  const newWO=date=>openWO({...blankWO(workOrders),scheduled:date,status:'Scheduled'});
  const saveWO=w=>{let x=w,extra={};const ex=workOrders.some(y=>y.id===w.id);if(!ex&&workOrders.some(y=>y.number===w.number))x={...w,number:nextWO(workOrders)};
    if(x.makePart&&x.status==='Completed'&&!x.makePart.received){const pt=parts.find(y=>y.id===x.makePart.partId);
      if(pt&&hpfConfirm(`Complete this work order and add ${x.makePart.qty} × ${pt.number} to stock? Components on its BOM are taken out of stock where enough is on hand.`)){const r=receiveMade(data,x);x={...x,makePart:{...x.makePart,received:true}};extra={invTx:[...r.txs,...invTx]};if(r.msg)hpfAlert(r.msg)}}
    update({workOrders:ex?workOrders.map(y=>y.id===x.id?x:y):[x,...workOrders],clients:addClient(x.customer,clients),...extra,...log(`Saved work order #${x.number}`)});setCurWO(x)};
  const removeWO=w=>{if(hpfConfirm(`Delete work order #${w.number}?`))update({workOrders:workOrders.filter(y=>y.id!==w.id),...trashIt('wo',w,`Work order #${w.number}`),...log(`Deleted work order #${w.number}`)})};
  const woToInvoice=w=>{const inv={...blank('Invoice',docs,company),customer:{...w.customer},job:w.job,projectId:w.projectId||'',items:[{id:uid(),category:'Labor / Service',description:w.description||'Work performed',qty:1,rate:0}]};inv.number=next('Invoice',docs);update({docs:[inv,...docs],workOrders:workOrders.map(y=>y.id===w.id?{...y,invoiceNumber:inv.number}:y)});open(inv)};
  const addEstimatorTask=(doc,hrs)=>{
    const proj=projects.find(p=>p.id===doc.projectId);if(!proj)return;
    const lv=tasks.filter(t=>t.projectId===proj.id&&!t.phase),last=lv.map(t=>t.start).filter(okDate).sort().pop()||(okDate(proj.start)?proj.start:today());
    const ord=Math.max(0,...tasks.filter(t=>t.projectId===proj.id).map(x=>+x.ord||0))+1,name=doc.job?`Fabrication – ${doc.job}`:`Fabrication – ${doc.type} #${doc.number}`;
    const nt={id:nid(),projectId:proj.id,code:`T${String(lv.length+1).padStart(2,'0')}`,name,phase:false,ms:false,parentId:'',ord,start:last,startTime:'08:00',days:0,dh:Number(hrs.toFixed(2)),assignee:'',status:'Not Started',pct:0,hours:'',notes:`From the Time & Parts Estimate on ${doc.type} #${doc.number}`,deps:[],baseline:null};
    update({tasks:[...tasks,nt],...log(`Added a Gantt task from the time estimate on ${doc.type} #${doc.number} to ${proj.name}`)});
    hpfAlert(`Added "${name}" to ${proj.name}'s Gantt (${hrs.toFixed(2)} hours).`);
  };
  const log=text=>({activity:[{id:uid(),at:Date.now(),user:user.name,text},...activity].slice(0,500)});
  const makeRecurring=d=>{const r={id:uid(),name:d.customer.name||'Invoice',customer:{...d.customer},job:d.job,items:d.items.map(x=>({category:x.category,description:x.description,qty:x.qty,rate:x.rate})),tax:d.tax,notes:d.notes,terms:d.terms,every:1,next:addMonths(d.date,1),active:true};update({recurring:[r,...recurring]});hpfAlert(`Recurring invoice set up. A new draft will be created on ${fd(r.next)}. Manage it on the Documents page.`)};
  const putDoc=(d,patch)=>{const nd={...d,...patch};return docs.some(x=>x.id===d.id)?docs.map(x=>x.id===d.id?nd:x):[nd,...docs]};
  const toWO=est=>{
    const ex=est.workOrderNumber&&workOrders.find(w=>w.number===est.workOrderNumber);if(ex){openWO(ex);return}
    const wo=woFromEstimate(est,workOrders);
    update({workOrders:[wo,...workOrders],docs:putDoc(est,{status:'Converted',workOrderNumber:wo.number,terms:termsFor(est)}),clients:addClient(est.customer,clients),...log(`Converted Estimate #${est.number} to Work Order #${wo.number}`)});openWO(wo)};
  const toProject=est=>{
    const ex=est.projectId&&projects.find(p=>p.id===est.projectId);if(ex){setPmReq({tab:'projects',open:ex.id});setPage('pm');return}
    const pr={...blankProject(projects),name:`${est.customer.name||'Project'}${est.job?` – ${est.job}`:''}`,client:{...est.customer},address:est.job||'',contract:Number(sum(est).sub.toFixed(2)),estimateNumber:est.number,
      sheet:{lines:est.items.filter(x=>x.description).map(x=>({id:uid(),category:x.category==='Material'?'Materials':x.category==='Labor / Service'?'Labor':'Other',description:x.description,qty:x.qty,unit:'ea',cost:''})),contingency:0,markup:0}};
    update({projects:[pr,...projects],docs:putDoc(est,{status:'Converted',projectId:pr.id,terms:termsFor(est)}),workOrders:workOrders.map(w=>w.estimateNumber===est.number?{...w,projectId:pr.id}:w),clients:addClient(est.customer,clients),...log(`Converted Estimate #${est.number} to Project ${pr.name}`)});
    setPmReq({tab:'projects',open:pr.id});setPage('pm')};
  const projectToInvoice=p=>{
    const inv=blank('Invoice',docs,company);inv.customer={...p.client};inv.job=p.address||p.name;inv.projectId=p.id;
    const sh=p.sheet||{lines:[]},priced=sh.lines.filter(l=>l.description&&+l.cost>0),billedSub=docs.filter(d=>d.type==='Invoice'&&d.projectId===p.id).reduce((a,d)=>a+sum(d).sub,0),f=(1+(+sh.contingency||0)/100)*(1+(+sh.markup||0)/100);
    if(!billedSub&&priced.length)inv.items=priced.map(l=>({id:uid(),category:l.category==='Labor'?'Labor / Service':l.category==='Materials'?'Material':'Expense',description:l.description,qty:l.qty,rate:Number(((+l.cost||0)*f).toFixed(2))}));
    else if((+p.contract||0)-billedSub>0.005)inv.items=[{id:uid(),category:'Labor / Service',description:billedSub?`Balance of contract: ${p.name}`:`Contract: ${p.name}`,qty:1,rate:Number(((+p.contract)-billedSub).toFixed(2))}];
    open(inv)};
  const openPM=(tab,id)=>{setPmReq({tab,openId:id});setPage('pm')};
  const goSearch=r=>{if(r.type==='Client'){setViewReq({id:r.id});setPage('clients')}
    else if(r.type==='Project'){setPmReq({tab:'projects',open:r.id});setPage('pm')}
    else if(r.type==='Part'){setInvReq({tab:'parts',open:r.id});setPage('inv')}
    else if(r.type==='WorkOrder'){const w=workOrders.find(x=>x.id===r.id);if(w)openWO(w)}
    else{const d=docs.find(x=>x.id===r.id);if(d)open(d)}};
  const startPO=v=>{setPmAct({type:'po',vendor:v.id,n:Date.now()});setPage('pm')};
  const trashIt=(kind,item,label)=>({trash:[{id:uid(),kind,item,label,at:Date.now()},...trash]});
  const estimateFromProject=pr=>{const sh=pr.sheet||{lines:[],contingency:0,markup:0},f=(1+(+sh.contingency||0)/100)*(1+(+sh.markup||0)/100),e=blank('Estimate',docs,company);
    e.customer={...pr.client};e.job=pr.address||pr.name;e.projectId=pr.id;
    const its=sh.lines.filter(l=>l.description).map(l=>({id:uid(),category:l.category==='Labor'?'Labor / Service':l.category==='Materials'?'Material':'Expense',description:l.description,qty:l.qty,rate:Number(((+l.cost||0)*f).toFixed(2))}));if(its.length)e.items=its;open(e)};
  const startFor=(type,c)=>{const d=blank(type,docs,company);d.customer=asCust(c);open(d)};
  const restore=d=>update({suppliers:d.suppliers||suppliers,parts:d.parts||parts,boms:d.boms||boms,invTx:d.invTx||invTx,reservations:d.reservations||reservations,tasks:d.tasks||tasks,projects:d.projects||projects,purchaseOrders:d.purchaseOrders||purchaseOrders,rfqs:d.rfqs||rfqs,rfis:d.rfis||rfis,clients:d.clients||clients,workOrders:d.workOrders||workOrders,docs:d.docs||[],expenses:d.expenses||[],employees:d.employees||employees,payroll:d.payroll||payroll,company:d.company||company});
  mref.current=a=>{
    if(a==='back')return goBack();
    if(a==='preview')return openPreview(document.querySelector('.paper')?'.paper':'main',(document.querySelector('main h1')||{}).textContent||'Print preview');
    const press=re=>{const b=[...document.querySelectorAll('main button')].find(x=>!x.disabled&&re.test(x.textContent.trim()));if(b)b.click();return !!b};
    const focusSearch=()=>{const el=[...document.querySelectorAll('main input')].find(x=>/earch/i.test(x.placeholder||''));if(el){el.focus();if(el.select)el.select();return true}return false};
    if(a==='settings')return setPage('settings');
    if(a==='new-project'){setProjSeed(blankProject(projects));return setPage('pm')}
    if(a.startsWith('goto:'))return setPage({pm:'pm',clients:'clients',workorders:'workorders',mfg:'inv',time:'time',finance:'finance',alerts:'home'}[a.slice(5)]||'home');
    if(a==='new'){
      if(page==='pm')setProjSeed(blankProject(projects));
      else if(page==='inv')setInvAsk({type:'part',n:Date.now()});
      else if(page==='finance')setFinAsk({type:'expense',n:Date.now()});
      else if(page==='workorders')openWO(blankWO(workOrders));
      else if(page==='clients'){setClientSeed({id:uid(),name:'',phone:'',email:'',address:'',notes:'',created:today()});setPage('clients')}
      else if(page==='employees'&&isOwner)setEmpSeed(blankEmp());
      else open(blank('Invoice',docs,company));
      return}
    if(a==='save')return press(/^Save(?!\s*(PDF|&))/i);
    if(a==='print')return press(/^Print/i)||window.print();
    if(a==='export')return press(/^Export/i)||setPage('finance');
    if(a==='search'){if(!focusSearch()){setPage('docs');setTimeout(focusSearch,200)}}
  };
  if(POP)return <Co.Provider value={company}><Proj.Provider value={projects}><PopGantt data={data} update={update} log={log}/></Proj.Provider></Co.Provider>;
  return <Co.Provider value={company}><Proj.Provider value={projects}><FinCtx.Provider value={{data,isOwner}}><ExpandCtx.Provider value={xa}>
    <Header go={setPage} user={user} logout={logout} isOwner={isOwner} canBack={hist.current.length>0} onBack={goBack} clients={clients} docs={docs} projects={projects} parts={parts} workOrders={workOrders} goSearch={goSearch}/>
    {page==='home'&&<Dashboard docs={docs} expenses={expenses} open={open} restore={restore} data={data}/>}
    {page==='docs'&&<Documents purchaseOrders={purchaseOrders} rfqs={rfqs} rfis={rfis} openPM={openPM} projects={projects} workOrders={workOrders} openWO={openWO} openProject={x=>{setPmReq({tab:'projects',open:x.id});setPage('pm')}} docs={docs} open={open} toWO={toWO} toProject={toProject} remove={removeDoc} recurring={recurring} update={update}/>}
    {page==='edit'&&<Editor doc={current} setDoc={setCurrent} save={save} go={setPage} toWO={toWO} toProject={toProject} clients={clients} priceList={priceList} makeRecurring={makeRecurring} estimatorComponents={data.estimatorComponents} estimatorStyles={data.estimatorStyles} estimatorTemplates={data.estimatorTemplates} updateLib={update} projects={projects} addToGantt={addEstimatorTask}/>}
    {page==='preview'&&<Preview doc={current} go={setPage} expenses={expenses}/>}
    {page==='finance'&&<Finance suppliers={suppliers} ask={finAsk} clearAsk={()=>setFinAsk(null)} docs={docs} expenses={expenses} saveDocs={saveDocs} saveExpenses={saveExpenses} employees={employees} payroll={payroll} update={update} isOwner={isOwner} trashIt={trashIt} log={log} company={company} mileage={mileage} timeEntries={timeEntries} workOrders={workOrders} projects={projects} purchaseOrders={purchaseOrders}/>}
    {page==='clients'&&<Clients clients={clients} docs={docs} workOrders={workOrders} projects={projects} update={update} open={open} openWO={openWO} openProject={x=>{setPmReq({tab:'projects',open:x.id});setPage('pm')}} startFor={startFor} trashIt={trashIt} log={log} viewReq={viewReq} clearView={()=>setViewReq(null)} seed={clientSeed} clearSeed={()=>setClientSeed(null)}/>}
    {page==='time'&&<TimeClock employees={employees} entries={timeEntries} workOrders={workOrders} projects={projects} docs={docs} update={update} isOwner={isOwner}/>}
    {page==='employees'&&isOwner&&<Employees ctx={{docs,workOrders,projects,employees}} employees={employees} payroll={payroll} entries={timeEntries} update={update} trashIt={trashIt} log={log} seed={empSeed} clearSeed={()=>setEmpSeed(null)}/>}
    {page==='pm'&&<ProjectMgmt data={data} update={update} isOwner={isOwner} log={log} trashIt={trashIt} newEstimateFor={estimateFromProject} toInvoice={projectToInvoice} act={pmAct} clearAct={()=>setPmAct(null)} seed={projSeed} clearSeed={()=>setProjSeed(null)} req={pmReq} clearReq={()=>setPmReq(null)}/>}
    {page==='inv'&&<InventoryPage openWO={openWO} startPO={startPO} openPM={openPM} ask={invAsk} clearAsk={()=>setInvAsk(null)} data={data} update={update} log={log} trashIt={trashIt} req={invReq} clearReq={()=>setInvReq(null)}/>}
    {page==='estimator'&&<Estimator data={data} update={update}/>}
    {page==='workorders'&&<WorkOrders list={workOrders} open={openWO} remove={removeWO} docs={docs} newWO={newWO} openDoc={open}/>}
    {page==='woedit'&&<WOEditor data={data} update={update} exists={workOrders.some(x=>x.id===curWO.id)} isOwner={isOwner} clients={clients} wo={curWO} setWo={setCurWO} save={saveWO} go={setPage} employees={employees} toInvoice={woToInvoice}/>}
    {page==='wopreview'&&<WOPreview wo={curWO} go={setPage}/>}
    {page==='settings'&&<Settings isOwner={isOwner} data={data} update={update} user={user} applyData={applyData} folder={folder} logout={logout} restore={restore}/>}
    <div className={'quick'+(['pm','inv','finance'].includes(page)?' ctx':'')}>{page==='pm'?<><button onClick={()=>setProjSeed(blankProject(projects))}>+ Project</button><button onClick={()=>setPmAct({type:'po',n:Date.now()})}>+ Purchase Order</button><button onClick={()=>setPmAct({type:'rfq',n:Date.now()})}>+ RFQ</button><button onClick={()=>setPmAct({type:'rfi',n:Date.now()})}>+ RFI</button></>:page==='inv'?<><button onClick={()=>setInvAsk({type:'part',n:Date.now()})}>+ Part</button><button onClick={()=>setInvAsk({type:'supplier',n:Date.now()})}>+ Vendor</button><button onClick={()=>setInvAsk({type:'reserve',n:Date.now()})}>Reserve Part</button><button onClick={()=>setInvAsk({type:'tx',n:Date.now()})}>Inventory Transaction</button></>:page==='finance'?<><button onClick={()=>setFinAsk({type:'expense',n:Date.now()})}>+ Expense</button><button onClick={()=>setFinAsk({type:'trip',n:Date.now()})}>+ Trip</button>{isOwner&&<button onClick={()=>setFinAsk({type:'pay',n:Date.now()})}>Record Pay</button>}</>:<><button onClick={()=>open(blank('Estimate',docs,company))}>+ Estimate</button><button onClick={()=>{setProjSeed(blankProject(projects));setPage('pm')}}>+ Project</button><button onClick={()=>openWO(blankWO(workOrders))}>+ Work Order</button><button onClick={()=>open(blank('Invoice',docs,company))}>+ Invoice</button><button onClick={()=>{setClientSeed({id:uid(),name:'',phone:'',email:'',address:'',notes:'',created:today()});setPage('clients')}}>+ Client</button>{isOwner&&<button onClick={()=>{setEmpSeed(blankEmp());setPage('employees')}}>+ Employee</button>}</>}<span className="gap"/><button onClick={()=>setPage('time')}>Time Clock</button><button onClick={()=>setPage('settings')}>Settings</button><small className="ver">{BETA}</small></div>
    <datalist id="hpf-vendors">{suppliers.map(v=><option key={v.id} value={v.name}/>)}</datalist>
    {pv&&<PrintShell title={pv.title} html={pv.html} onClose={()=>setPv(null)}/>}
  </ExpandCtx.Provider></FinCtx.Provider></Proj.Provider></Co.Provider>;
}
function Calendar({workOrders,docs,openWO,newWO,open}){
  const[m,setM]=useState(today().slice(0,7));
  const[y,mo]=m.split('-').map(Number),first=new Date(y,mo-1,1),start=new Date(y,mo-1,1-first.getDay());
  const days=Array.from({length:42},(_,i)=>{const d=new Date(start);d.setDate(start.getDate()+i);return d});
  const shift=n=>setM(ymd(new Date(y,mo-1+n,1)).slice(0,7));
  const unsched=workOrders.filter(w=>!w.scheduled&&w.status!=='Completed'&&w.status!=='Cancelled');
  return <><div className="bar"><div><h2>{first.toLocaleString('en-US',{month:'long',year:'numeric'})}</h2></div><div className="actions"><button onClick={()=>shift(-1)}>← Previous</button><button onClick={()=>setM(today().slice(0,7))}>Today</button><button onClick={()=>shift(1)}>Next →</button></div></div>
    <p className="caption">Blue: new or scheduled · Orange: in progress · Grey: completed · Outlined: invoice due. Click a day's + to schedule a new work order.</p>
    <div className="cal"><div className="calh">{['Sun','Mon','Tue','Wed','Thu','Fri','Sat'].map(d=><b key={d}>{d}</b>)}</div>
      <div className="calg">{days.map(d=>{const k=ymd(d);
        const wos=workOrders.filter(w=>w.scheduled===k&&w.status!=='Cancelled'),due=docs.filter(x=>x.type==='Invoice'&&x.due===k&&sum(x).balance>0);
        return <div key={k} className={'cell'+(k.slice(0,7)===m?'':' out')+(k===today()?' now':'')}>
          <div className="dn"><span>{d.getDate()}</span><button className="plus" title="New work order on this day" onClick={()=>newWO(k)}>+</button></div>
          {wos.map(w=><button key={w.id} className={'chip st-'+w.status.replace(/\s/g,'')} title={`${w.number} · ${w.job||''} · ${w.assignedTo||'Unassigned'}`} onClick={()=>openWO(w)}>{w.customer.name||'No customer'}</button>)}
          {due.map(x=><button key={x.id} className="chip due" title={`Balance ${money(sum(x).balance)}`} onClick={()=>open(x)}>Due #{x.number}</button>)}</div>})}</div></div>
    {unsched.length>0&&<section className="panel chartCard"><h2>Not scheduled yet</h2><table><thead><tr><th>Work order</th><th>Customer / job</th><th>Status</th><th></th></tr></thead><tbody>{unsched.map(w=><tr key={w.id}><td>#{w.number}</td><td>{w.customer.name||'—'}<small>{w.job}</small></td><td>{w.status}</td><td><button className="text" onClick={()=>openWO(w)}>Open</button></td></tr>)}</tbody></table></section>}</>;
}
function WorkOrders({list,open,remove,docs,newWO,openDoc}){
  const[view,setView]=useState('list'),[cap,setCap]=useState(150),[q,setQ]=useState(''),[st,setSt]=useState('All'),m=today().slice(0,7);
  const rows=list.filter(w=>(st==='All'||w.status===st)&&(w.number+w.customer.name+w.job+w.assignedTo).toLowerCase().includes(q.toLowerCase()));
  const n=f=>list.filter(f).length;
  return <main><div className="bar"><h1>Work Orders</h1><div className="actions"><select value={st} onChange={e=>setSt(e.target.value)}>{['All',...WO_STATUS].map(x=><option key={x}>{x}</option>)}</select><input placeholder="Search number, customer, job" value={q} onChange={e=>setQ(e.target.value)}/></div></div>
    <div className="tabs"><button className={view==='list'?'active':''} onClick={()=>setView('list')}>List</button><button className={view==='cal'?'active':''} onClick={()=>setView('cal')}>Calendar</button></div>
    {view==='cal'?<Calendar workOrders={list} docs={docs} openWO={open} newWO={newWO} open={openDoc}/>:<>
    <section className="metrics"><Metric value={n(w=>w.status==='New'||w.status==='Scheduled')} label="New or scheduled"/><Metric value={n(w=>w.status==='In Progress')} label="In progress"/><Metric value={n(w=>w.status==='Completed'&&(w.completedOn||w.date).startsWith(m))} label="Completed this month"/></section>
    <section className="panel"><table><thead><tr><th>Work order</th><th>Customer / job</th><th>Scheduled</th><th>Assigned</th><th>Priority</th><th>Status</th><th></th></tr></thead><tbody>
      {rows.slice(0,cap).map(w=><tr key={w.id}><td><b>#{w.number}</b><small>{[w.estimateNumber&&`Estimate #${w.estimateNumber}`,w.invoiceNumber&&`Invoice #${w.invoiceNumber}`].filter(Boolean).join(' · ')}</small></td><td>{w.customer.name||'—'}<small>{w.job}</small></td><td>{fd(w.scheduled)||'—'}</td><td>{w.assignedTo||'—'}</td><td>{w.priority}</td><td>{w.status}</td><td><button className="text" onClick={()=>open(w)}>Open</button><button className="text danger" onClick={()=>remove(w)}>Delete</button></td></tr>)}
    </tbody></table><ShowAll n={rows.length} cap={cap} onAll={()=>setCap(1e9)}/>{!rows.length&&<div className="empty">No work orders yet. Use + Work Order in the left column to create one.</div>}</section></>}</main>;
}
function WOHours({wo,entries,employees,isOwner}){const es=entries.filter(t=>t.woId===wo.id&&eh(t)>0);if(!es.length)return null;return <p className="notice">Time clocked on this work order: <b>{es.reduce((a,t)=>a+eh(t),0).toFixed(2)} h</b> by {new Set(es.map(t=>t.employeeId)).size} employee(s){isOwner&&<> · labor cost <b>{money(es.reduce((a,t)=>a+eh(t)*entryRate(t,employees),0))}</b></>}</p>}
function MakeNote({wo}){const x=useContext(FinCtx),pt=x&&x.data.parts.find(p=>p.id===wo.makePart.partId);return <p className="notice">This work order makes <b>{wo.makePart.qty} × {pt?pt.number:'(part)'}</b> in-house. Set it to Completed and Save to add the finished parts to stock{wo.makePart.received?' (already added)':''}.</p>}
function WOEditor({wo,setWo,save,go,employees,toInvoice,clients,data,update,isOwner,exists}){const[view,setView]=useState(null);
  const addPhotos=async(kind,files)=>{const out=[];for(const f of files)out.push({id:uid(),kind,src:await readImage(f,1000),caption:''});setWo(o=>({...o,photos:[...(o.photos||[]),...out]}))};
  const put=(k,v)=>setWo(o=>({...o,[k]:v})),cust=(k,v)=>setWo(o=>({...o,customer:{...o.customer,[k]:v}}));
  const task=(i,k,v)=>setWo(o=>({...o,tasks:o.tasks.map((t,n)=>n===i?{...t,[k]:v}:t)}));
  const setStatus=v=>setWo(o=>({...o,status:v,completedOn:v==='Completed'?today():o.completedOn}));
  return <main><div className="bar"><div><p>{wo.status} work order{wo.estimateNumber?` · from Estimate #${wo.estimateNumber}`:''}</p><h1>Work Order <em>#{wo.number}</em></h1></div>
    <div className="actions"><button onClick={()=>go('workorders')}>Close</button><button onClick={()=>{save(wo);go('wopreview')}}>Preview / Print</button>
      {!wo.invoiceNumber&&<button className="orange" onClick={()=>{save(wo);toInvoice(wo)}}>Create invoice</button>}<button className="orange" onClick={()=>{save(wo);go('workorders')}}>Save</button></div></div>
    {wo.makePart&&<MakeNote wo={wo}/>}
    <section className="grid"><div className="card"><h2>Customer & job</h2>
      <ClientPick clients={clients} onPick={c=>setWo(o=>({...o,customer:asCust(c)}))}/><div className="twos"><Field label="Company name"><input value={wo.customer.company||''} onChange={e=>cust('company',e.target.value)}/></Field><Field label="Contact name"><input value={wo.customer.contact||''} onChange={e=>cust('contact',e.target.value)}/></Field></div><Field label="Customer name"><input value={wo.customer.name} onChange={e=>cust('name',e.target.value)}/></Field>
      <Field label="Customer address"><textarea value={wo.customer.address} onChange={e=>cust('address',e.target.value)}/></Field>
      <div className="twos"><Field label="Phone"><input value={wo.customer.phone} onChange={e=>cust('phone',e.target.value)}/></Field><Field label="Email"><input value={wo.customer.email} onChange={e=>cust('email',e.target.value)}/></Field></div>
      <Field label="Job location"><textarea value={wo.job} onChange={e=>put('job',e.target.value)}/></Field><ProjectPick value={wo.projectId} onChange={v=>put('projectId',v)}/><Field label="Billed on invoice (for job costing)"><select value={wo.invoiceNumber||''} onChange={e=>put('invoiceNumber',e.target.value)}><option value="">Not invoiced yet</option>{data.docs.filter(d=>d.type==='Invoice').map(d=><option key={d.id} value={d.number}>#{d.number} {d.customer.name}</option>)}</select></Field></div>
    <div className="card"><h2>Scheduling</h2>
      <div className="twos"><Field label="Work order number"><input value={wo.number} onChange={e=>put('number',e.target.value)}/></Field><Field label="Status"><select value={wo.status} onChange={e=>setStatus(e.target.value)}>{WO_STATUS.map(x=><option key={x}>{x}</option>)}</select></Field></div>
      <div className="twos"><Field label="Scheduled date"><input type="date" value={wo.scheduled} onChange={e=>put('scheduled',e.target.value)}/></Field><Field label="Priority"><select value={wo.priority} onChange={e=>put('priority',e.target.value)}><option>Low</option><option>Normal</option><option>High</option><option>Urgent</option></select></Field></div>
      <div className="twos"><Field label="Assigned to"><input list="hpf-staff" value={wo.assignedTo} onChange={e=>put('assignedTo',e.target.value)}/><datalist id="hpf-staff">{employees.map(e=><option key={e.id} value={e.name}/>)}</datalist></Field><Field label="Estimated hours"><input type="number" step=".25" value={wo.estHours} onChange={e=>put('estHours',e.target.value)}/></Field></div></div></section>
    <section className="card"><h2>Work to be done</h2><Field label="Description"><textarea value={wo.description} onChange={e=>put('description',e.target.value)}/></Field>
      <div className="tasks">{wo.tasks.map((t,i)=><div key={t.id}><input type="checkbox" checked={t.done} onChange={e=>task(i,'done',e.target.checked)}/><input value={t.text} placeholder="Task" onChange={e=>task(i,'text',e.target.value)}/><button className="remove" onClick={()=>setWo(o=>({...o,tasks:o.tasks.filter((_,n)=>n!==i)}))}>×</button></div>)}</div>
      <div className="adds"><button onClick={()=>setWo(o=>({...o,tasks:[...o.tasks,{id:uid(),text:'',done:false}]}))}>+ Task</button></div></section>
    <TimePanel data={data} update={update} woId={wo.id} isOwner={isOwner} exists={exists}/>
    <section className="grid"><div className="card"><h2>Materials needed</h2><textarea value={wo.materials} onChange={e=>put('materials',e.target.value)}/></div><div className="card"><h2>Notes</h2><textarea value={wo.notes} onChange={e=>put('notes',e.target.value)}/></div></section>
    <section className="card chartCard"><h2>Photos</h2><div className="adds"><label className="add">+ Before photos<input type="file" accept="image/*" multiple hidden onChange={e=>addPhotos('Before',e.target.files)}/></label><label className="add">+ After photos<input type="file" accept="image/*" multiple hidden onChange={e=>addPhotos('After',e.target.files)}/></label></div>
      <div className="thumbs">{(wo.photos||[]).map(ph=><figure key={ph.id}><img src={ph.src} onClick={()=>setView(ph.src)}/><figcaption><b>{ph.kind}</b><input value={ph.caption} placeholder="Caption" onChange={e=>setWo(o=>({...o,photos:o.photos.map(x=>x.id===ph.id?{...x,caption:e.target.value}:x)}))}/><button className="text danger" onClick={()=>setWo(o=>({...o,photos:o.photos.filter(x=>x.id!==ph.id)}))}>Remove</button></figcaption></figure>)}</div></section>
    <section className="card chartCard"><h2>Customer sign-off</h2>{wo.signature?<><img className="sigimg" src={wo.signature} alt="Customer signature"/><p className="caption">Signed {fd(wo.signedOn)}</p><button className="add" onClick={()=>setWo(o=>({...o,signature:'',signedOn:''}))}>Clear signature</button></>:<SignaturePad onSave={src=>setWo(o=>({...o,signature:src,signedOn:today()}))}/>}</section>{view&&<ImgView src={view} onClose={()=>setView(null)}/>}</main>;
}
function WOPreview({wo,go}){
  const B=useContext(Co);
  return <main className="preview"><div className="bar"><button onClick={()=>go('woedit')}>← Back to edit</button><PdfButtons name={`Work Order ${wo.number}`} client={wo.customer.name} to={wo.customer.email} subject={`${B.name} Work Order #${wo.number}`} body={`Hello ${wo.customer.name||''},\n\nAttached is work order #${wo.number}.\n\nThank you,\n${B.name}\n${B.phone}`}/></div>
    <article className="paper"><div className="paperHead"><div>{B.logo&&<img className="plogo" src={B.logo} alt=""/>}<h1>{B.name}</h1><p>{B.address}<br/>{B.phone} · {B.email}</p></div><div><h2>Work Order</h2><b>#{wo.number}</b><p>Scheduled: {fd(wo.scheduled)||'—'}<br/>Priority: {wo.priority} · {wo.status}</p></div></div>
      <div className="bill"><h3>Customer</h3><CustHead c={wo.customer}/><p>{wo.customer.address}<br/>{wo.customer.phone}<br/>{wo.customer.email}</p>{wo.job&&<p><b>Job location:</b> {wo.job}</p>}<p><b>Assigned to:</b> {wo.assignedTo||'—'}{wo.estHours&&<> · <b>Est. hours:</b> {wo.estHours}</>}</p></div>
      <h3>Work to be done</h3><p>{wo.description}</p>
      {wo.tasks.length>0&&<table><thead><tr><th style={{width:40}}>Done</th><th>Task</th></tr></thead><tbody>{wo.tasks.map(t=><tr key={t.id}><td>{t.done?'☑':'☐'}</td><td>{t.text}</td></tr>)}</tbody></table>}
      {wo.materials&&<><h3>Materials needed</h3><p>{wo.materials}</p></>}{wo.notes&&<><h3>Notes</h3><p>{wo.notes}</p></>}
      {(wo.photos||[]).length>0&&<><h3>Photos</h3><div className="pgrid">{wo.photos.map(ph=><figure key={ph.id}><img src={ph.src}/><figcaption>{ph.kind}{ph.caption&&` · ${ph.caption}`}</figcaption></figure>)}</div></>}<div className="space"/><div className="sig"><div>Technician signature / date</div><div>{wo.signature&&<img className="sigimg" src={wo.signature} alt=""/>}Customer sign-off / date{wo.signedOn&&` · ${fd(wo.signedOn)}`}</div></div>
      <footer>{B.name} · {B.address} · {B.phone} · {B.email}</footer></article></main>;
}
function ClientPick({clients,onPick}){
  if(!clients.length)return null;
  return <Field label="Choose from client database"><select value="" onChange={e=>{const c=clients.find(x=>x.id===e.target.value);if(c)onPick(c)}}><option value="">Select a client to fill in the details…</option>{[...clients].sort((a,b)=>a.name.localeCompare(b.name)).map(c=><option key={c.id} value={c.id}>{c.name}</option>)}</select></Field>;
}
function Clients({clients,docs,workOrders,projects,update,open,openWO,openProject,startFor,seed,clearSeed,trashIt,log,viewReq,clearView}){
  const Bc=useContext(Co);
  const[q,setQ]=useState(''),[draft,setDraft]=useState(null),[viewId,setViewId]=useState(null),[ctab,setCtab]=useState('clients'),[cap,setCap]=useState(200);
  useEffect(()=>{if(seed){setDraft(seed);setViewId(null);clearSeed()}},[seed]);
  useEffect(()=>{if(viewReq){setViewId(viewReq.id);setDraft(null);clearView()}},[viewReq]);
  const key=n=>(n||'').trim().toLowerCase();
  const idxD=useMemo(()=>{const m=new Map();docs.forEach(d=>{const k=key(d.customer.name),a=m.get(k);if(a)a.push(d);else m.set(k,[d])});return m},[docs]);
  const idxW=useMemo(()=>{const m=new Map();workOrders.forEach(w=>{const k=key(w.customer.name),a=m.get(k);if(a)a.push(w);else m.set(k,[w])});return m},[workOrders]);
  const owedMap=useMemo(()=>{const m=new Map();idxD.forEach((arr,k)=>m.set(k,arr.filter(d=>d.type==='Invoice').reduce((a,d)=>a+sum(d).balance,0)));return m},[idxD]);
  const idxP=useMemo(()=>{const m=new Map();(projects||[]).forEach(p=>{const k=key((p.client||{}).name);if(!k)return;const a=m.get(k);if(a)a.push(p);else m.set(k,[p])});return m},[projects]);
  const docsOf=c=>idxD.get(key(c.name))||[],wosOf=c=>idxW.get(key(c.name))||[],projsOf=c=>idxP.get(key(c.name))||[];
  const invs=c=>docsOf(c).filter(d=>d.type==='Invoice'),owedOf=c=>owedMap.get(key(c.name))||0;
  const saveClient=()=>{
    const nm=(draft.name||draft.company||draft.contact||'').trim();if(!nm)return;const c={...draft,name:nm},old=clients.find(x=>x.id===c.id);
    if(clients.some(x=>x.id!==c.id&&key(x.name)===key(c.name)))return hpfAlert('A client with that name already exists.');
    const p={clients:old?clients.map(x=>x.id===c.id?c:x):[c,...clients]};
    if(old&&key(old.name)!==key(c.name)){const rn=o=>key(o.customer.name)===key(old.name)?{...o,customer:{...o.customer,name:c.name}}:o;p.docs=docs.map(rn);p.workOrders=workOrders.map(rn)}
    update(p);setDraft(null)};
  const remove=c=>{if(hpfConfirm(`Delete client ${c.name}? Their invoices, estimates and work orders stay.`)){update({clients:clients.filter(x=>x.id!==c.id),...trashIt('client',c,c.name),...log(`Deleted client ${c.name}`)});setViewId(null)}};
  const cancelDraft=useGuard(draft,()=>draft&&saveClient(),()=>setDraft(null));
  const f=k=>e=>setDraft({...draft,[k]:e.target.value});
  const v=clients.find(c=>c.id===viewId);
  const dup=draft&&(()=>{const nm=key(draft.name||draft.company||draft.contact),em=key(draft.email),ph=(draft.phone||'').replace(/\D/g,'');if(!nm&&!em&&ph.length<7)return null;
    const hit=clients.find(x=>x.id!==draft.id&&((nm&&key(x.name)===nm)||(nm&&key(x.company)===nm)||(em&&key(x.email)===em)||(ph.length>=7&&(x.phone||'').replace(/\D/g,'')===ph)));
    return hit?{c:hit,exact:!!nm&&key(hit.name)===nm}:null})();
  const doImport=recs=>{const seen=new Set(clients.map(c=>key(c.name))),add=[];let skip=0;
    recs.forEach(r=>{const nm=(r.name||r.company||r.contact||'').trim();if(!nm||seen.has(key(nm))){skip++;return}seen.add(key(nm));add.push({id:uid(),name:nm,company:r.company||'',contact:r.contact||'',phone:r.phone||'',email:r.email||'',address:r.address||'',notes:r.notes||'',created:today()})});
    if(!add.length)return hpfAlert(`Nothing to import. ${skip} row(s) had no name or already exist.`);
    if(hpfConfirm(`Import ${add.length} new client(s)?${skip?` ${skip} row(s) skipped (no name, or already in your list).`:''}`))update({clients:[...add,...clients],...log(`Imported ${add.length} clients from CSV`)})};
  const stmt=v?statementOf(v,docsOf(v),Bc):null;
  const rows=clients.filter(c=>(c.name+(c.company||'')+(c.contact||'')+c.phone+c.email+c.address).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.name.localeCompare(b.name));
  if(draft)return <main><div className="bar"><h1>{clients.some(x=>x.id===draft.id)?'Edit client':'New client'}</h1><div className="actions"><button onClick={cancelDraft}>Cancel (Esc)</button><button className="orange" onClick={saveClient}>Save client (Ctrl+S)</button></div></div>
    {dup&&<p className="notice">{dup.exact?'A client with this name already exists':'This looks like an existing client (same phone or email)'}: <b>{dup.c.company||dup.c.name}</b>. {dup.exact?'You will not be able to save a second one with the same name. ':''}<button className="text" onClick={()=>{if(!DIRTY.v||hpfConfirm(LEAVE)){DIRTY.v=false;setDraft(null);setViewId(dup.c.id)}}}>Open that client</button></p>}
    <section className="card"><h2>Company</h2><div className="twos"><Field label="Company name"><input value={draft.company||''} onChange={f('company')} autoFocus/></Field><Field label="Name shown on documents (defaults to the company name)"><input value={draft.name} onChange={f('name')}/></Field></div></section>
    <section className="card"><h2>Contact information</h2><div className="twos"><Field label="Contact name"><input value={draft.contact||''} onChange={f('contact')}/></Field><Field label="Contact phone"><input value={draft.phone} onChange={f('phone')}/></Field></div><div className="twos"><Field label="Contact email"><input value={draft.email} onChange={f('email')}/></Field><Field label="Billing / mailing address"><textarea value={draft.address} onChange={f('address')}/></Field></div><Field label="Notes"><textarea value={draft.notes} onChange={f('notes')}/></Field></section></main>;
  if(v){const dl=docsOf(v),wl=wosOf(v),inv=invs(v);return <main><div className="bar"><div><p>CLIENT</p><h1>{v.company||v.name}</h1></div><div className="actions"><button onClick={()=>setViewId(null)}>← All clients</button><button onClick={()=>setDraft(v)}>Edit</button><button onClick={()=>window.dispatchEvent(new CustomEvent('hpf-preview',{detail:{html:stmt.html,title:`Statement · ${v.company||v.name}`}}))}>Print statement</button><button onClick={()=>api.mailto({to:v.email||'',subject:`Statement from ${Bc.name}`,body:stmt.text})}>Email statement</button><button onClick={()=>startFor('Estimate',v)}>+ Estimate</button><button className="orange" onClick={()=>startFor('Invoice',v)}>+ Invoice</button></div></div>
    <section className="metrics"><Metric value={money(inv.reduce((a,d)=>a+sum(d).total,0))} label="Total invoiced"/><Metric value={money(inv.reduce((a,d)=>a+sum(d).paid,0))} label="Total paid"/><Metric value={money(owedOf(v))} label="Balance due"/></section>
    <section className="card"><h2>Contact information</h2><KV rows={[['Company',v.company],['Billed as',v.company&&v.name!==v.company?v.name:''],['Contact name',v.contact],['Contact phone',v.phone],['Contact email',v.email],['Billing / mailing address',v.address],['Notes',v.notes]]}/></section>
    <section className="panel chartCard"><h2>Invoices & estimates</h2><table><thead><tr><th>Document</th><th>Date</th><th>Status</th><th>Total</th><th>Balance due</th><th></th></tr></thead><tbody>{dl.map(d=><tr key={d.id} className={d.type==='Invoice'&&sum(d).balance>0?'owed':''}><td><b>{d.type}</b><small>#{d.number}</small></td><td>{fd(d.date)}</td><td>{d.status}</td><td>{money(sum(d).total)}</td><td>{d.type==='Invoice'&&sum(d).balance>0?<b className="balance">{money(sum(d).balance)}</b>:'—'}</td><td><button className="text" onClick={()=>open(d)}>Open</button></td></tr>)}</tbody></table>{!dl.length&&<div className="empty">No documents for this client yet.</div>}</section>
    <section className="panel chartCard"><h2>Work orders</h2><table><thead><tr><th>Work order</th><th>Scheduled</th><th>Status</th><th></th></tr></thead><tbody>{wl.map(w=><tr key={w.id}><td>#{w.number}</td><td>{fd(w.scheduled)||'—'}</td><td>{w.status}</td><td><button className="text" onClick={()=>openWO(w)}>Open</button></td></tr>)}</tbody></table>{!wl.length&&<div className="empty">No work orders for this client yet.</div>}</section>
    <section className="panel chartCard"><h2>Projects</h2><table><thead><tr><th>Project</th><th>Status</th><th>Start</th><th></th></tr></thead><tbody>{projsOf(v).map(p=><tr key={p.id}><td><b>{p.name||p.number}</b><small>{p.number}</small></td><td>{p.status}</td><td>{fd(p.start)||'—'}</td><td><button className="text" onClick={()=>openProject(p)}>Open</button></td></tr>)}</tbody></table>{!projsOf(v).length&&<div className="empty">No projects for this client yet.</div>}</section></main>}
  return <main><div className="bar"><h1>Clients</h1><div className="actions"><input placeholder="Search name, phone, email, address" value={q} onChange={e=>setQ(e.target.value)}/><CsvImport fields={CLIENT_FIELDS} fname="clients-template.csv" template={`Company,Contact name,Name shown on documents,Contact phone,Contact email,Address,Notes\n${csvQ('Acme Co')},${csvQ('Jane Smith')},,${csvQ('631-555-0100')},${csvQ('jane@acme.com')},${csvQ('1 Main St, Holbrook, NY')},\n`} onRecords={doImport}/></div></div>
    <div className="tabs"><button className={ctab==='clients'?'active':''} onClick={()=>setCtab('clients')}>Clients</button><button className={ctab==='rec'?'active':''} onClick={()=>setCtab('rec')}>Receivables</button></div>
    {ctab==='rec'?<ClientReceivables docs={docs}/>:<section className="panel"><table><thead><tr><th>Client / company</th><th>Contact name · phone · email</th><th>Address</th><th>Documents</th><th>Balance due</th><th></th></tr></thead><tbody>
      {rows.slice(0,cap).map(c=><tr key={c.id} className={owedOf(c)>0?'owed':''}><td><b>{c.company||c.name}</b>{c.company&&c.name!==c.company&&<small>{c.name}</small>}</td><td>{c.contact||'—'}<small>{c.phone?`Phone: ${c.phone}`:''}</small><small>{c.email?`Email: ${c.email}`:''}</small></td><td>{c.address||'—'}</td><td>{docsOf(c).length}</td><td>{owedOf(c)>0?<b className="balance">{money(owedOf(c))}</b>:'—'}</td><td><button className="text" onClick={()=>setViewId(c.id)}>View</button><button className="text" onClick={()=>setDraft(c)}>Edit</button><button className="text danger" onClick={()=>remove(c)}>Delete</button></td></tr>)}
    </tbody></table><ShowAll n={rows.length} cap={cap} onAll={()=>setCap(1e9)}/>{!rows.length&&<div className="empty">No clients yet. Use + Client in the left column, or save an invoice, estimate or work order and the customer is added for you.</div>}</section>}</main>;
}
function Auth({users,recovery,onLogin,onCreate,onReset}){
  const first=!users.length,[mode,setMode]=useState('login'),[f,setF]=useState({name:'',username:'',pw:'',pw2:'',key:''}),[err,setErr]=useState(''),[rem,setRem]=useState(false),[pending,setPending]=useState(null),B=useContext(Co);
  const set=k=>e=>setF({...f,[k]:e.target.value});
  const remember=u=>{if(rem)localStorage.setItem('hpf_remember',JSON.stringify({id:u.id,h:u.hash.slice(0,16),until:Date.now()+30*864e5}))};
  const checkPw=()=>f.pw.length<6?'Password must be at least 6 characters.':f.pw!==f.pw2?'Passwords do not match.':'';
  const go=async e=>{e.preventDefault();setErr('');
    if(mode==='recover'){
      const u=users.find(x=>x.username===f.username.trim().toLowerCase()&&x.role==='Owner');
      if(!recovery||!u||await hashPw(f.key.replace(/[^A-Za-z0-9]/g,'').toUpperCase(),recovery.salt)!==recovery.hash)return setErr('That username and recovery key do not match an owner account.');
      const bad=checkPw();if(bad)return setErr(bad);
      const salt=crypto.randomUUID();await onReset(u.id,salt,await hashPw(f.pw,salt));setMode('login');setF({...f,pw:'',pw2:'',key:''});return setErr('Password changed. Sign in with the new password.');
    }
    if(first){
      if(!f.name||!f.username)return setErr('Enter your name and a username.');const bad=checkPw();if(bad)return setErr(bad);
      const nu=await makeUser(f.name,f.username,'Owner',f.pw),r=await makeRecovery();remember(nu);setPending({nu,rec:r.rec,key:r.key});return;
    }
    const u=users.find(x=>x.username===f.username.trim().toLowerCase());
    if(!u||await hashPw(f.pw,u.salt)!==u.hash)return setErr('Wrong username or password.');
    remember(u);onLogin(u);
  };
  if(pending)return <div className="card auth"><h2>Save your recovery key</h2><p>If you forget your password, this key is the only way back in. Write it down and keep it somewhere safe. It is shown only once.</p><p className="reckey">{pending.key}</p><button className="orange add" onClick={()=>onCreate(pending.nu,pending.rec)}>I saved it, continue</button></div>;
  return <form className="card auth" onSubmit={go}><div className="logo">✓</div><h2>{first?'Create the owner account':mode==='recover'?'Reset owner password':'Sign in'}</h2><p className="caption">{B.name} · Handy Paper Forces</p>
    {first&&<Field label="Your name"><input value={f.name} onChange={set('name')}/></Field>}
    <Field label="Username"><input value={f.username} onChange={set('username')} autoFocus/></Field>
    {mode==='recover'&&<Field label="Recovery key"><input value={f.key} onChange={set('key')} placeholder="XXXX-XXXX-XXXX-XXXX"/></Field>}
    <Field label={mode==='recover'?'New password':'Password'}><input type="password" value={f.pw} onChange={set('pw')}/></Field>
    {(first||mode==='recover')&&<Field label="Confirm password"><input type="password" value={f.pw2} onChange={set('pw2')}/></Field>}
    {mode==='login'&&<label className="check"><input type="checkbox" checked={rem} onChange={e=>setRem(e.target.checked)}/>Keep me signed in on this computer for 30 days</label>}
    {err&&<p className="notice">{err}</p>}<button className="orange add" type="submit">{first?'Create account':mode==='recover'?'Reset password':'Sign in'}</button>
    {!first&&<button type="button" className="text" onClick={()=>{setErr('');setMode(mode==='login'?'recover':'login')}}>{mode==='login'?'Forgot password? Use recovery key':'Back to sign in'}</button>}</form>;
}
function monthStats(docs,expenses,m){
  const inv=docs.filter(d=>d.type==='Invoice'&&d.date.startsWith(m));
  const issued=inv.reduce((a,d)=>a+sum(d).total,0);
  const paid=docs.filter(d=>d.type==='Invoice').flatMap(d=>d.payments||[]).filter(p=>(p.date||'').startsWith(m)).reduce((a,p)=>a+(+p.amount||0),0);
  const spent=expenses.filter(e=>e.date.startsWith(m)).reduce((a,e)=>a+(+e.amount||0),0);
  return{inv,issued,paid,spent};
}

function Dashboard({docs,expenses,open,restore,data}){const B=useContext(Co);
  const{issued,paid,spent}=monthStats(docs,expenses,today().slice(0,7));
  return <main>
    <section className="hero"><p>{B.name.toUpperCase()}</p><h1>Professional paperwork,<br/><em>without the paperwork headache.</em></h1><span>Create documents, track money, and see your business performance.</span></section>
    <section className="metrics"><Metric value={money(issued)} label="Invoiced this month"/><Metric value={money(paid)} label="Payments received this month"/><Metric value={money(spent)} label="Expenses this month"/></section>
    <OverduePanel docs={docs} open={open}/><section className="panel chartCard"><h2>Recent documents</h2><DocTable docs={docs.slice(0,8)} open={open}/>{!docs.length&&<div className="empty">No documents yet. Use + Invoice or + Estimate to start.</div>}</section>
      </main>;
}

function DocTable({docs,open,convert,remove}){
  return <table><thead><tr><th>Document</th><th>Customer</th><th>Date</th><th>Status</th><th>Total</th><th></th></tr></thead><tbody>
    {docs.map(d=><tr key={d.id}><td><b>{d.type}</b><small>#{d.number}</small></td><td>{d.customer.name||'—'}</td><td>{fd(d.date)}</td><td>{d.status}<Overdue d={d}/></td><td>{money(sum(d).total)}</td>
      <td><button className="text" onClick={()=>open(d)}>Open</button>
        {convert&&d.type==='Estimate'&&d.status!=='Converted'&&<button className="text" onClick={()=>convert(d)}>Convert</button>}
        {remove&&<button className="text danger" onClick={()=>remove(d)}>Delete</button>}</td></tr>)}
  </tbody></table>;
}
function Documents({docs,open,toWO,toProject,remove,recurring,update,projects,workOrders,openWO,openProject,purchaseOrders,rfqs,rfis,openPM}){
  const[q,setQ]=useState(''),ql=q.toLowerCase();
  const list=useMemo(()=>docs.filter(d=>(d.number+d.customer.name+d.type+d.status+(d.job||'')).toLowerCase().includes(ql)),[docs,ql]);
  const many=!!q&&list.length>80,fo=!!q&&!many;
  const px=useMemo(()=>{const g=(arr,f)=>{const m=new Map();arr.forEach(x=>{const k=f(x);if(!k)return;const a=m.get(k);if(a)a.push(x);else m.set(k,[x])});return m};return{d:g(docs,x=>x.projectId),w:g(workOrders,x=>x.projectId),p:g(purchaseOrders,x=>x.projectId),q:g(rfqs,x=>x.projectId),i:g(rfis,x=>x.projectId)}},[docs,workOrders,purchaseOrders,rfqs,rfis]);
  const kinds=[['Invoice','Invoices'],['Estimate','Estimates']];
  return <main><div className="bar"><h1>Documents</h1><input placeholder="Search client, number, status" value={q} onChange={e=>setQ(e.target.value)}/></div>
    {many&&<p className="caption">{list.length} documents match. Type more to narrow the search and the folders open on their own, or open a folder yourself.</p>}
    {kinds.map(([type,label])=>{
      const items=list.filter(d=>d.type===type),by={};
      items.forEach(d=>{const k=(d.customer.name||'').trim().toLowerCase();(by[k]=by[k]||{name:d.customer.name||'(No client)',docs:[]}).docs.push(d)});
      const clients=Object.values(by).sort((a,b)=>a.name.localeCompare(b.name));
      const owed=type==='Invoice'?items.reduce((a,d)=>a+sum(d).balance,0):0;
      return <Fold key={type} force={fo} head={<><b>{label}</b><span>{clients.length} client{clients.length===1?'':'s'} · {items.length} {items.length===1?'document':'documents'}{type==='Invoice'?` · ${money(owed)} due`:''}</span></>}>
        {clients.map(c=>{const bal=type==='Invoice'?c.docs.reduce((a,d)=>a+sum(d).balance,0):0;
          return <Fold key={c.name} force={fo} head={<><b>{c.name}</b><span>{c.docs.length} · {type==='Invoice'?(bal>0?`${money(bal)} due`:'paid up'):money(c.docs.reduce((a,d)=>a+sum(d).total,0))}</span></>}>
            <table><thead><tr><th>{type} number</th><th>Date</th><th>Status</th><th>Total</th>{type==='Invoice'&&<th>Balance</th>}<th></th></tr></thead><tbody>
              {c.docs.map(d=><tr key={d.id} className={'doc'+(isOver(d)?' owed':'')}><td><b>#{d.number}</b></td><td>{fd(d.date)}</td><td>{d.status}<Overdue d={d}/></td><td>{money(sum(d).total)}</td>{type==='Invoice'&&<td>{sum(d).balance>0?<b className="balance">{money(sum(d).balance)}</b>:'—'}</td>}
                <td><button className="text" onClick={()=>open(d)}>Open</button>{type==='Estimate'&&<><button className="text" onClick={()=>toWO(d)}>{d.workOrderNumber?'Open Work Order':'→ Work Order'}</button><button className="text" onClick={()=>toProject(d)}>{d.projectId?'Open Project':'→ Project'}</button></>}<button className="text danger" onClick={()=>remove(d)}>Delete</button></td></tr>)}</tbody></table></Fold>})}
        {!clients.length&&<div className="empty">{q?'No matches.':`No ${label.toLowerCase()} yet. Use + ${type} in the left column.`}</div>}</Fold>})}
    {(()=>{
      const cnt=pr=>['d','w','p','q','i'].reduce((a,k)=>a+(px[k].get(pr.id)||[]).length,0)+(pr.files||[]).length;
      const formsOf=pr=>[...(px.d.get(pr.id)||[]).map(d=>({k:'d'+d.id,type:d.type,num:'#'+d.number,date:d.date,status:d.status,amt:sum(d).total,go:()=>open(d)})),
        ...(px.w.get(pr.id)||[]).map(w=>({k:'w'+w.id,type:'Work Order',num:'#'+w.number,date:w.scheduled||w.date,status:w.status,amt:null,go:()=>openWO(w)})),
        ...(px.p.get(pr.id)||[]).map(o=>({k:'p'+o.id,type:'Purchase Order',num:'#'+o.number,date:o.date,status:o.status,amt:poTotal(o),go:()=>openPM('po',o.id)})),
        ...(px.q.get(pr.id)||[]).map(r=>({k:'q'+r.id,type:'RFQ',num:'#'+r.number,date:r.date,status:r.status,amt:null,go:()=>openPM('rfq',r.id)})),
        ...(px.i.get(pr.id)||[]).map(r=>({k:'i'+r.id,type:'RFI',num:'#'+r.number,date:r.date,status:r.status,amt:+r.costImpact||null,go:()=>openPM('rfi',r.id)})),
        ...(pr.files||[]).map(f=>({k:'f'+f.id,type:(f.ext||'').toUpperCase()+' file',num:f.name,date:new Date(f.addedAt).toISOString().slice(0,10),status:'',amt:null,go:()=>api.fileOpen({rel:f.rel})}))].sort((a,b)=>(a.date||'')<(b.date||'')?1:-1);
      const items=projects.filter(pr=>!ql||(pr.name+pr.client.name+pr.number+pr.status).toLowerCase().includes(ql)||formsOf(pr).some(f=>(f.num+f.type).toLowerCase().includes(ql))),by={};
      items.forEach(pr=>{const g=pr.client.name||'(No client)';(by[g]=by[g]||[]).push(pr)});const groups=Object.entries(by).sort((a,b)=>a[0].localeCompare(b[0]));
      return <Fold force={fo} head={<><b>Projects</b><span>{groups.length} client{groups.length===1?'':'s'} · {items.length} project{items.length===1?'':'s'} · {items.reduce((a,pr)=>a+cnt(pr),0)} forms</span></>}>
        {groups.map(([g,pl])=><Fold key={g} force={fo} head={<><b>{g}</b><span>{pl.length}</span></>}>
          {pl.map(pr=><Fold key={pr.id} force={fo} head={<><b>{pr.name}</b><span>#{pr.number} · {pr.status} · {cnt(pr)} {cnt(pr)===1?'form':'forms'}</span></>}>{(()=>{const forms=formsOf(pr);return <>
            <table><thead><tr><th>Form</th><th>Number / file</th><th>Date</th><th>Status</th><th>Amount</th><th></th></tr></thead><tbody>
              <tr className="doc"><td>Project</td><td><b>{pr.name}</b></td><td>{fd(pr.start)||'—'}</td><td>{pr.status}</td><td>—</td><td><button className="text" onClick={()=>openProject(pr)}>Open project</button></td></tr>
              {forms.map(f=><tr key={f.k} className="doc"><td>{f.type}</td><td><b>{f.num}</b></td><td>{fd(f.date)||'—'}</td><td>{f.status||'—'}</td><td>{f.amt==null?'—':money(f.amt)}</td><td><button className="text" onClick={f.go}>Open</button></td></tr>)}</tbody></table>
            {!forms.length&&<div className="empty">No forms are linked to this project yet. Pick this project on an invoice, estimate, work order, PO, RFQ or RFI.</div>}</>})()}</Fold>)}</Fold>)}
        {!items.length&&<div className="empty">{q?'No matches.':'No projects yet. Use + Project in the left column.'}</div>}</Fold>})()}
    <FolderList label="Work Orders" forceOpen={fo} items={workOrders.filter(x=>!ql||(x.number+x.customer.name+x.status+(x.job||'')).toLowerCase().includes(ql))} groupOf={x=>x.customer.name} empty={q?'No matches.':'No work orders yet. Use + Work Order in the left column.'} head={['Work order','Scheduled','Status','Assigned']}
      row={x=><tr key={x.id} className="doc"><td><b>#{x.number}</b><small>{x.job}</small></td><td>{fd(x.scheduled)||'—'}</td><td>{x.status}</td><td>{x.assignedTo||'—'}</td><td><button className="text" onClick={()=>openWO(x)}>Open</button></td></tr>}/>
    <Recurring recurring={recurring} update={update}/></main>;
}

function Editor({doc,setDoc,save,go,toWO,toProject,clients,priceList,makeRecurring,estimatorComponents,estimatorStyles,estimatorTemplates,updateLib,projects,addToGantt}){
  const put=(path,value)=>setDoc(old=>{const n=structuredClone(old);let o=n;for(let i=0;i<path.length-1;i++)o=o[path[i]];o[path.at(-1)]=value;return n});
  const item=(i,k,v)=>setDoc(o=>({...o,items:o.items.map((x,n)=>n===i?{...x,[k]:v}:x)}));
  const add=cat=>setDoc(o=>({...o,items:[...o.items,{id:uid(),category:cat,description:'',qty:1,rate:0}]}));
  const payment=(i,k,v)=>setDoc(o=>({...o,payments:o.payments.map((x,n)=>n===i?{...x,[k]:v}:x)}));
  const t=sum(doc),isInv=doc.type==='Invoice';
  return <main>
    <div className="bar"><div><p>{doc.status} {doc.type}{doc.workOrderNumber?` · Work Order #${doc.workOrderNumber}`:''}</p><h1>{doc.type} <em>#{doc.number}</em></h1></div>
      <div className="actions"><button onClick={()=>go('home')}>Close</button>{doc.type==='Invoice'&&<button onClick={()=>makeRecurring(doc)}>Repeat monthly</button>}<button onClick={()=>{save(doc);go('preview')}}>Preview</button>
        {doc.type==='Estimate'&&<><button className="orange" onClick={()=>toWO(doc)}>{doc.workOrderNumber?'Open Work Order':'Convert to Work Order'}</button><button className="orange" onClick={()=>toProject(doc)}>{doc.projectId?'Open Project':'Convert to Project'}</button></>}
        <button className="orange" onClick={()=>{save(doc);go('docs')}}>Save</button></div></div>
    <JobCosts doc={doc}/>
    <section className="grid">
      <div className="card"><h2>Customer & job</h2>
        <ClientPick clients={clients} onPick={c=>setDoc(o=>({...o,customer:asCust(c)}))}/><div className="twos"><Field label="Company name"><input value={doc.customer.company||''} onChange={e=>put(['customer','company'],e.target.value)}/></Field><Field label="Contact name"><input value={doc.customer.contact||''} onChange={e=>put(['customer','contact'],e.target.value)}/></Field></div><Field label="Customer name"><input value={doc.customer.name} onChange={e=>put(['customer','name'],e.target.value)}/></Field>
        <Field label="Customer address"><textarea value={doc.customer.address} onChange={e=>put(['customer','address'],e.target.value)}/></Field>
        <div className="twos"><Field label="Phone"><input value={doc.customer.phone} onChange={e=>put(['customer','phone'],e.target.value)}/></Field><Field label="Email"><input value={doc.customer.email} onChange={e=>put(['customer','email'],e.target.value)}/></Field></div>
        <Field label="Job location"><textarea value={doc.job} onChange={e=>put(['job'],e.target.value)}/></Field><ProjectPick value={doc.projectId} onChange={v=>put(['projectId'],v)}/>{doc.type==='Invoice'&&<WOPickInv value={doc.woId} onChange={v=>put(['woId'],v)}/>}</div>
      <div className="card"><h2>Document details</h2>
        <div className="twos"><Field label={`${doc.type} number`}><input value={doc.number} onChange={e=>put(['number'],e.target.value)}/></Field>
          <Field label="Status"><select value={doc.status} onChange={e=>put(['status'],e.target.value)}><option>Draft</option><option>Sent</option><option>{isInv?'Paid':'Approved'}</option>{doc.type==='Estimate'&&<option>Converted</option>}</select></Field></div>
        <div className="twos"><Field label="Date"><input type="date" value={doc.date} onChange={e=>put(['date'],e.target.value)}/></Field><Field label={isInv?'Due date':'Valid until'}><input type="date" value={doc.due} onChange={e=>put(['due'],e.target.value)}/></Field></div>
        <Field label="Tax option"><select value={doc.tax} onChange={e=>put(['tax'],e.target.value)}>{Object.entries(TAX).map(([n,r])=><option key={n} value={n}>{n} ({r}%)</option>)}</select></Field>{doc.type==='Estimate'&&<Field label="Deposit requested (% of total)"><input type="number" min="0" max="100" value={doc.depositPct||''} onChange={e=>put(['depositPct'],e.target.value)}/></Field>}</div>
    </section>
    <section className="card"><h2>Labor, expenses & materials</h2>
      <table className="items"><thead><tr><th>Category</th><th>Description</th><th>Qty.</th><th>Rate</th><th>Amount</th><th></th></tr></thead><tbody>
        {doc.items.map((x,i)=><tr key={x.id}>
          <td><select value={x.category} onChange={e=>item(i,'category',e.target.value)}>{lineOptions(x.category).map(c=><option key={c}>{c}</option>)}</select></td>
          <td><input value={x.description} onChange={e=>item(i,'description',e.target.value)}/></td>
          <td><input type="number" value={x.qty} onChange={e=>item(i,'qty',e.target.value)}/></td>
          <td><input type="number" step=".01" value={x.rate} onChange={e=>item(i,'rate',e.target.value)}/></td>
          <td>{money(x.qty*x.rate)}</td>
          <td><button className="remove" onClick={()=>setDoc(o=>({...o,items:o.items.filter((_,n)=>n!==i)}))}>×</button></td></tr>)}
      </tbody></table>
      <div className="adds"><button onClick={()=>add('Labor / Service')}>+ Labor / Service</button><button onClick={()=>add('Material')}>+ Material</button><button onClick={()=>add('Expense')}>+ Expense</button>{priceList.length>0&&<select className="plpick" value="" onChange={e=>{const x=priceList.find(q=>q.id===e.target.value);if(x)setDoc(o=>({...o,items:[...o.items,{id:uid(),category:x.category,description:x.description,qty:1,rate:x.rate}]}))}}><option value="">+ From price list…</option>{priceList.map(q=><option key={q.id} value={q.id}>{q.description} ({money(q.rate)})</option>)}</select>}</div>
    </section>
    {doc.type==='Estimate'&&<section className="card"><Fold head={<h2 style={{margin:0}}>Time &amp; Parts Estimate</h2>}><EstimatorPanel doc={doc} setDoc={setDoc} estimatorComponents={estimatorComponents} estimatorStyles={estimatorStyles} estimatorTemplates={estimatorTemplates} update={updateLib} project={(projects||[]).find(p=>p.id===doc.projectId)} onAddToGantt={hrs=>addToGantt(doc,hrs)}/></Fold></section>}
    {doc.type==='Estimate'&&<section className="card"><Fold head={<h2 style={{margin:0}}>Attachments</h2>}><EstimateFiles doc={doc} setDoc={setDoc}/></Fold></section>}
    <section className="grid">
      <div className="card"><h2>Payments, notes & terms</h2>
        {isInv&&<><button className="add" onClick={()=>setDoc(o=>({...o,payments:[...o.payments,{id:uid(),date:today(),method:'Cash',reference:'',amount:''}]}))}>+ Record payment</button>
          {doc.payments.map((p,i)=><div className="payment" key={p.id}>
            <input type="date" value={p.date} onChange={e=>payment(i,'date',e.target.value)}/>
            <select value={p.method} onChange={e=>payment(i,'method',e.target.value)}>{METHODS.map(m=><option key={m}>{m}</option>)}</select>
            <input value={p.reference} placeholder="Reference" onChange={e=>payment(i,'reference',e.target.value)}/>
            <input type="number" value={p.amount} placeholder="Amount" onChange={e=>payment(i,'amount',e.target.value)}/>
            <button className="remove" onClick={()=>setDoc(o=>({...o,payments:o.payments.filter((_,n)=>n!==i)}))}>×</button></div>)}</>}
        <Field label="Notes"><textarea value={doc.notes} onChange={e=>put(['notes'],e.target.value)}/></Field>
        <Field label="Terms (set automatically)"><textarea readOnly value={termsFor(doc)}/></Field></div>
      <Totals doc={doc} t={t} paidLabel="Amount paid"/>
    </section>
  </main>;
}
function Totals({doc,t,paidLabel}){
  return <div className="total"><p>Subtotal <b>{money(t.sub)}</b></p><p>{doc.tax} ({t.rate}%) <b>{money(t.tax)}</b></p><h2>Total <b>{money(t.total)}</b></h2>
    {doc.type==='Estimate'&&+doc.depositPct>0&&<p>Deposit requested ({doc.depositPct}%) <b>{money(t.total*doc.depositPct/100)}</b></p>}{doc.type==='Invoice'&&<><p>{paidLabel} <b>{money(t.paid)}</b></p><h2 className="balance">Balance due <b>{money(t.balance)}</b></h2></>}</div>;
}

const SCALE_OPTS=['Job','Units','Panels','Structures'];
const blankEstimate=()=>({id:uid(),name:'',date:today(),style:'',width:96,height:168,multSingle:1,multDouble:2,multTriple:3,qtySingle:1,qtyDouble:0,qtyTriple:0,structures:0,shopHours:8,workers:1,overrides:{}});
function estimatorCalc(parts,est0){
  const est={...blankEstimate(),...est0,overrides:(est0&&est0.overrides)||{}};
  const included=c=>est.overrides[c.id]!==false;
  const inStyle=c=>!c.style||!est.style||c.style===est.style;
  const units=(Number(est.qtySingle)||0)+(Number(est.qtyDouble)||0)+(Number(est.qtyTriple)||0);
  const panels=(Number(est.multSingle)||0)*(Number(est.qtySingle)||0)+(Number(est.multDouble)||0)*(Number(est.qtyDouble)||0)+(Number(est.multTriple)||0)*(Number(est.qtyTriple)||0);
  const structures=Number(est.structures)||0;
  const longSide=Math.max(Number(est.width)||0,Number(est.height)||0);
  const scaleVal=s=>s==='Job'?1:s==='Units'?units:s==='Structures'?structures:panels;
  const calc=c=>{
    if(!inStyle(c))return{qty:0,min:0,hrs:0};
    if(!included(c))return{qty:0,min:0,hrs:0};
    if(c.structuresOnly&&!(structures>0))return{qty:0,min:0,hrs:0};
    if(c.overSized&&!(longSide>144))return{qty:0,min:0,hrs:0};
    const qty=(Number(c.qtyPer)||0)*scaleVal(c.scalesBy);
    const min=(Number(c.minEach)||0)*qty;
    return{qty,min,hrs:min/60};
  };
  const visible=parts.filter(inStyle);
  const groups=[];visible.forEach(c=>{let g=groups.find(x=>x.name===(c.group||'Other'));if(!g){g={name:c.group||'Other',parts:[]};groups.push(g)}g.parts.push(c)});
  const totalHrs=visible.reduce((a,c)=>a+calc(c).hrs,0);
  const shopDays=(Number(est.shopHours)||0)>0?totalHrs/Number(est.shopHours):0;
  const calDays=(Number(est.workers)||0)>0?shopDays/Number(est.workers):0;
  return{est,included,inStyle,units,panels,structures,longSide,calc,groups,totalHrs,shopDays,calDays};
}
const TEMPLATE_FIELDS=['width','height','multSingle','multDouble','multTriple','qtySingle','qtyDouble','qtyTriple','structures','shopHours','workers','overrides'];
const templateFrom=est=>{const t={};TEMPLATE_FIELDS.forEach(k=>t[k]=k==='overrides'?{...(est.overrides||{})}:est[k]);return t};
function StyleField({est,styles,templates,onSelectStyle,onSaveTemplate}){
  const selectStyle=v=>{const tmpl=(templates||{})[v];onSelectStyle(tmpl?{...tmpl,style:v}:{style:v})};
  const saveTemplate=()=>{if(!est.style)return;if(!hpfConfirm(`Save the current panel size, unit counts, structures, hours and include-checkboxes as the default template for "${est.style}"? Picking "${est.style}" will load these settings automatically from now on.`))return;onSaveTemplate(est.style,templateFrom(est))};
  return <><Field label="Fabrication style"><select value={est.style||''} onChange={e=>selectStyle(e.target.value)}><option value="">All / not style-specific</option>{styles.map(s=><option key={s}>{s}</option>)}</select></Field>
    {est.style?<button type="button" onClick={saveTemplate}>Save as "{est.style}" default</button>:null}</>;
}
function ComponentEditor({parts,styles,saveLib,saveStyles}){
  const putPart=(id,patch)=>saveLib(parts.map(c=>c.id===id?{...c,...patch}:c));
  const addPart=(patch)=>saveLib([...parts,{id:uid(),group:parts[parts.length-1]?.group||'Other',name:'New component',minEach:0,qtyPer:1,scalesBy:'Job',structuresOnly:false,overSized:false,style:'',note:'',...(patch||{})}]);
  const delPart=id=>{if(hpfConfirm('Remove this component from the estimator?'))saveLib(parts.filter(c=>c.id!==id))};
  const addStyle=()=>saveStyles([...styles,'New style']);
  const renameStyle=(i,v)=>{const name=v.trim(),old=styles[i];if(!name||name===old)return;if(styles.some((s,n)=>n!==i&&s===name))return;saveStyles(styles.map((s,n)=>n===i?name:s));if(old)saveLib(parts.map(c=>c.style===old?{...c,style:name}:c))};
  const delStyle=i=>{const old=styles[i];if(!hpfConfirm(`Delete the "${old}" fabrication style? Components set to it will switch to "Any".`))return;saveStyles(styles.filter((_,n)=>n!==i));if(old)saveLib(parts.map(c=>c.style===old?{...c,style:''}:c))};
  const[viewBy,setViewBy]=useState('group');
  const[extraGroups,setExtraGroups]=useState([]);
  const[dragId,setDragId]=useState(null);
  const[overKey,setOverKey]=useState(null);
  const groupNames=[...new Set(parts.map(c=>c.group))];
  for(const g of extraGroups)if(!groupNames.includes(g))groupNames.push(g);
  const newGroup=()=>{const n=(window.prompt?window.prompt('Name for the new group:'):'')||'';const name=n.trim();if(!name)return;if(!groupNames.includes(name))setExtraGroups(gs=>[...gs,name])};
  const renameGroup=(old,v)=>{const name=v.trim();if(!name||name===old)return;saveLib(parts.map(c=>c.group===old?{...c,group:name}:c));setExtraGroups(gs=>gs.map(g=>g===old?name:g))};
  const buckets=viewBy==='style'
    ?[{key:'',label:'Any (always shows, regardless of style)',parts:parts.filter(c=>!c.style),fixed:true},
      ...styles.map((s,i)=>({key:s,label:s,parts:parts.filter(c=>c.style===s),styleIdx:i}))]
    :groupNames.map(g=>({key:g,label:g,parts:parts.filter(c=>c.group===g)}));
  const field=viewBy==='style'?'style':'group';
  const drop=(e,key)=>{e.preventDefault();setOverKey(null);const id=e.dataTransfer.getData('text/plain')||dragId;if(id)putPart(id,{[field]:key});setDragId(null)};
  const addToBucket=b=>addPart(viewBy==='style'?{style:b.key}:{group:b.key});
  return <>
    <h2>Fabrication styles</h2>
    <p className="caption">Styles let the estimator show only the components that belong to one fabrication line (e.g. Perfect Fit vs Signature). A component set to "Any" always shows, regardless of the style picked.</p>
    <div className="adds">{styles.map((s,i)=><span key={i} className="stylechip"><input value={s} onChange={e=>renameStyle(i,e.target.value)}/><button className="remove" onClick={()=>delStyle(i)}>×</button></span>)}</div>
    <button onClick={addStyle}>+ Add style</button>
    <h2>Component list</h2>
    <p className="caption">Drag a component onto a different list below to move it there. Scales by: Job = once per job · Units = total units · Panels = Single×1, Double×2, Triple×3 · Structures = the Structures count above.</p>
    <div className="tabs"><button className={viewBy==='group'?'active':''} onClick={()=>setViewBy('group')}>By group</button><button className={viewBy==='style'?'active':''} onClick={()=>setViewBy('style')}>By fabrication style</button></div>
    {buckets.map((b,bi)=>{const inB=b.parts;return <div key={bi} className={'estGroupBucket'+(overKey===b.key?' over':'')}
      onDragOver={e=>{e.preventDefault();setOverKey(b.key)}} onDragLeave={()=>setOverKey(k=>k===b.key?null:k)} onDrop={e=>drop(e,b.key)}>
      <h3>{b.fixed?<span>{b.label}</span>:viewBy==='style'?<input className="groupName" value={b.label} onChange={e=>renameStyle(b.styleIdx,e.target.value)}/>:<input className="groupName" value={b.label} onChange={e=>renameGroup(b.key,e.target.value)}/>}</h3>
      <table className="estTbl estEdit">
        <thead><tr><th/><th>Component</th><th>{viewBy==='style'?'Group':'Style'}</th><th>Min each</th><th>Qty per</th><th>Scales by</th><th>Structures only</th><th>Oversize only</th><th>Note</th><th/></tr></thead>
        <tbody>{inB.map(c=><tr key={c.id} draggable onDragStart={e=>{e.dataTransfer.setData('text/plain',c.id);setDragId(c.id)}} onDragEnd={()=>{setDragId(null);setOverKey(null)}}>
          <td className="dragHandle" title={`Drag to move to another ${viewBy==='style'?'style':'group'}`}>⠿</td>
          <td><input value={c.name} onChange={e=>putPart(c.id,{name:e.target.value})}/></td>
          <td>{viewBy==='style'
            ?<select value={c.group} onChange={e=>e.target.value==='__new__'?newGroup():putPart(c.id,{group:e.target.value})}>{groupNames.map(g=><option key={g} value={g}>{g}</option>)}<option value="__new__">+ New group…</option></select>
            :<select value={c.style||''} onChange={e=>putPart(c.id,{style:e.target.value})}><option value="">Any</option>{styles.map(s=><option key={s} value={s}>{s}</option>)}</select>}</td>
          <td><input type="number" value={c.minEach} onChange={e=>putPart(c.id,{minEach:e.target.value})}/></td>
          <td><input type="number" value={c.qtyPer} onChange={e=>putPart(c.id,{qtyPer:e.target.value})}/></td>
          <td><select value={c.scalesBy} onChange={e=>putPart(c.id,{scalesBy:e.target.value})}>{SCALE_OPTS.map(s=><option key={s}>{s}</option>)}</select></td>
          <td><input type="checkbox" checked={!!c.structuresOnly} onChange={e=>putPart(c.id,{structuresOnly:e.target.checked})}/></td>
          <td><input type="checkbox" checked={!!c.overSized} onChange={e=>putPart(c.id,{overSized:e.target.checked})}/></td>
          <td><input value={c.note||''} onChange={e=>putPart(c.id,{note:e.target.value})}/></td>
          <td><button className="remove" onClick={()=>delPart(c.id)}>×</button></td>
        </tr>)}</tbody>
      </table>
      {!inB.length&&<p className="caption">Drop a component here to move it into "{b.label}".</p>}
      <button onClick={()=>addToBucket(b)}>+ Add component to {b.label}</button>
    </div>})}
    {viewBy==='group'?<button onClick={newGroup}>+ New group</button>:<button onClick={addStyle}>+ New style</button>}
  </>;
}
function EstimatorPanel({doc,setDoc,estimatorComponents,estimatorStyles,estimatorTemplates,update,project,onAddToGantt}){
  const parts=estimatorComponents&&estimatorComponents.length?estimatorComponents:DEFAULT_ESTIMATOR_PARTS;
  const styles=estimatorStyles&&estimatorStyles.length?estimatorStyles:DEFAULT_ESTIMATOR_STYLES;
  const[editLib,setEditLib]=useState(false);
  const putE=(k,v)=>setDoc(o=>({...o,estimator:{...(o.estimator||blankEstimate()),[k]:v}}));
  const putAllE=patch=>setDoc(o=>({...o,estimator:{...(o.estimator||blankEstimate()),...patch}}));
  const setOv=(id,v)=>putE('overrides',{...((doc.estimator||{}).overrides||{}),[id]:v});
  const saveLib=next=>update({estimatorComponents:next});
  const R=estimatorCalc(parts,doc.estimator||{});
  return <div className="estimator embedded">
    <div className="bar"><p className="caption">Confirm the component list once (or edit it here) — after that, just update the counts below and the parts needed and hours recalculate.</p><button onClick={()=>setEditLib(v=>!v)}>{editLib?'Done editing components':'Add / edit / delete components'}</button></div>
    {editLib?<ComponentEditor parts={parts} styles={styles} saveLib={next=>update({estimatorComponents:next})} saveStyles={next=>update({estimatorStyles:next})}/>:<>
    <div className="form4">
      <StyleField est={R.est} styles={styles} templates={estimatorTemplates} onSelectStyle={putAllE} onSaveTemplate={(name,tmpl)=>{update({estimatorTemplates:{...(estimatorTemplates||{}),[name]:tmpl}});hpfAlert(`Saved as the default template for "${name}".`)}}/>
      <Field label="Panel width (in)"><input type="number" value={R.est.width} onChange={e=>putE('width',e.target.value)}/></Field>
      <Field label="Panel height (in)"><input type="number" value={R.est.height} onChange={e=>putE('height',e.target.value)}/></Field>
      <Field label="Structures"><input type="number" value={R.est.structures} onChange={e=>putE('structures',e.target.value)}/></Field>
    </div>
    <table className="estTbl">
      <thead><tr><th>Unit type</th><th>Multiplier</th><th>Qty</th></tr></thead>
      <tbody>
        <tr><td>Single</td><td><input type="number" value={R.est.multSingle} onChange={e=>putE('multSingle',e.target.value)}/></td><td><input type="number" value={R.est.qtySingle} onChange={e=>putE('qtySingle',e.target.value)}/></td></tr>
        <tr><td>Double</td><td><input type="number" value={R.est.multDouble} onChange={e=>putE('multDouble',e.target.value)}/></td><td><input type="number" value={R.est.qtyDouble} onChange={e=>putE('qtyDouble',e.target.value)}/></td></tr>
        <tr><td>Triple</td><td><input type="number" value={R.est.multTriple} onChange={e=>putE('multTriple',e.target.value)}/></td><td><input type="number" value={R.est.qtyTriple} onChange={e=>putE('qtyTriple',e.target.value)}/></td></tr>
      </tbody>
    </table>
    <p className="notice">Units: <b>{R.units}</b> · Panels: <b>{R.panels}</b></p>
    {R.groups.map(g=>{const ghrs=g.parts.reduce((a,c)=>a+R.calc(c).hrs,0);return <div key={g.name}>
      <h2>{g.name} <small className="caption">{ghrs.toFixed(2)} hrs</small></h2>
      <table className="estTbl">
        <thead><tr><th>Part needed</th><th>Min each</th><th>Qty per</th><th>Include?</th><th>Qty needed</th><th>Hours</th></tr></thead>
        <tbody>{g.parts.map(c=>{const r=R.calc(c);return <tr key={c.id}>
          <td>{c.name}</td>
          <td>{c.minEach}</td>
          <td>{c.qtyPer}</td>
          <td><input type="checkbox" checked={R.included(c)} onChange={e=>setOv(c.id,e.target.checked)}/></td>
          <td>{r.qty.toFixed(2)}</td><td>{r.hrs.toFixed(2)}</td>
        </tr>})}</tbody>
      </table>
    </div>})}
    <h2>Total: {R.totalHrs.toFixed(2)} hours (~{R.shopDays.toFixed(2)} shop days)</h2>
    {project?<button className="orange" onClick={()=>onAddToGantt(R.totalHrs)}>Add task to {project.name}'s Gantt ({R.totalHrs.toFixed(2)} hrs)</button>:<p className="caption">Link this estimate to a project (above, under Customer &amp; job) to add the estimated hours as a Gantt task.</p>}
    </>}
  </div>;
}
function Estimator({data,update}){
  const parts=data.estimatorComponents&&data.estimatorComponents.length?data.estimatorComponents:DEFAULT_ESTIMATOR_PARTS;
  const styles=data.estimatorStyles&&data.estimatorStyles.length?data.estimatorStyles:DEFAULT_ESTIMATOR_STYLES;
  const estimates=data.estimates||[];
  const[est,setEst]=useState(blankEstimate());
  const[editLib,setEditLib]=useState(false);
  const put=(k,v)=>setEst(o=>({...o,[k]:v}));
  const setOv=(id,v)=>setEst(o=>({...o,overrides:{...o.overrides,[id]:v}}));
  const R=estimatorCalc(parts,est);
  const saveLib=next=>update({estimatorComponents:next});
  const saveEst=()=>{const all=estimates.some(x=>x.id===est.id)?estimates.map(x=>x.id===est.id?est:x):[est,...estimates];update({estimates:all});hpfAlert('Estimate saved.')};
  const saveAsNew=()=>{const copy={...est,id:uid(),name:est.name?`${est.name} (copy)`:'Copy'};setEst(copy);update({estimates:[copy,...estimates]})};
  const loadEst=id=>{const e=estimates.find(x=>x.id===id);if(e)setEst({...blankEstimate(),...e,overrides:{...e.overrides}})};
  const delEst=()=>{if(!estimates.some(x=>x.id===est.id))return;if(hpfConfirm(`Delete saved estimate "${est.name||'Untitled'}"?`))update({estimates:estimates.filter(x=>x.id!==est.id)})};
  return <main className="estimator">
    <div className="bar"><div><h1>Manufacturing Time Estimator</h1><p className="caption">Estimate shop hours from panel, unit and structure counts. Edit the component list to match your shop notes.</p></div>
      <div className="actions"><button onClick={()=>window.dispatchEvent(new CustomEvent('hpf-preview',{detail:{sel:'.estimator-print',title:`Time Estimate · ${est.name||'Untitled'}`}}))}>Print preview</button><button onClick={()=>setEditLib(v=>!v)}>{editLib?'Done editing components':'Add / edit / delete components'}</button></div></div>
    <section className="card">
      <div className="form4">
        <Field label="Job / Quote"><input value={est.name} onChange={e=>put('name',e.target.value)}/></Field>
        <Field label="Date"><input type="date" value={est.date} onChange={e=>put('date',e.target.value)}/></Field>
        <Field label="Saved estimates"><select value={estimates.some(x=>x.id===est.id)?est.id:''} onChange={e=>e.target.value?loadEst(e.target.value):setEst(blankEstimate())}><option value="">New / unsaved</option>{estimates.map(e=><option key={e.id} value={e.id}>{e.name||'Untitled'} — {fd(e.date)}</option>)}</select></Field>
        <div className="actions"><button onClick={saveEst}>Save</button><button onClick={saveAsNew}>Save as new</button>{estimates.some(x=>x.id===est.id)&&<button className="text danger" onClick={delEst}>Delete</button>}<button onClick={()=>setEst(blankEstimate())}>New</button></div>
      </div>
    </section>
    {editLib?<section className="card"><ComponentEditor parts={parts} styles={styles} saveLib={next=>update({estimatorComponents:next})} saveStyles={next=>update({estimatorStyles:next})}/></section>:<>
    <section className="card">
      <h2>Panel size</h2>
      <div className="form4">
        <StyleField est={est} styles={styles} templates={data.estimatorTemplates} onSelectStyle={patch=>setEst(o=>({...o,...patch}))} onSaveTemplate={(name,tmpl)=>{update({estimatorTemplates:{...(data.estimatorTemplates||{}),[name]:tmpl}});hpfAlert(`Saved as the default template for "${name}".`)}}/>
        <Field label="Width (in)"><input type="number" value={est.width} onChange={e=>put('width',e.target.value)}/></Field>
        <Field label="Height (in)"><input type="number" value={est.height} onChange={e=>put('height',e.target.value)}/></Field>
        <p className="notice">{(Number(est.width)/12||0).toFixed(1)}′ × {(Number(est.height)/12||0).toFixed(1)}′. Long side {R.longSide}″{R.longSide>144?' — over 144″, so oversize-only components count.':''}</p>
      </div>
      <h2>Units &amp; structures</h2>
      <table className="estTbl">
        <thead><tr><th>Unit type</th><th>Multiplier</th><th>Qty</th></tr></thead>
        <tbody>
          <tr><td>Single</td><td><input type="number" value={est.multSingle} onChange={e=>put('multSingle',e.target.value)}/></td><td><input type="number" value={est.qtySingle} onChange={e=>put('qtySingle',e.target.value)}/></td></tr>
          <tr><td>Double</td><td><input type="number" value={est.multDouble} onChange={e=>put('multDouble',e.target.value)}/></td><td><input type="number" value={est.qtyDouble} onChange={e=>put('qtyDouble',e.target.value)}/></td></tr>
          <tr><td>Triple</td><td><input type="number" value={est.multTriple} onChange={e=>put('multTriple',e.target.value)}/></td><td><input type="number" value={est.qtyTriple} onChange={e=>put('qtyTriple',e.target.value)}/></td></tr>
        </tbody>
      </table>
      <p className="notice">Units (Single+Double+Triple): <b>{R.units}</b> · Panels (×1/×2/×3): <b>{R.panels}</b></p>
      <Field label="Structures"><input type="number" value={est.structures} onChange={e=>put('structures',e.target.value)}/></Field>
    </section>
    <section className="card estimator-print">
      {R.groups.map(g=>{const ghrs=g.parts.reduce((a,c)=>a+R.calc(c).hrs,0);return <div key={g.name}>
        <h2>{g.name}</h2>
        <table className="estTbl">
          <thead><tr><th>Component</th><th>Min each</th><th>Qty per</th><th>Scales by</th><th>Include?</th><th>Total qty</th><th>Total min</th><th>Total hrs</th></tr></thead>
          <tbody>{g.parts.map(c=>{const r=R.calc(c);return <tr key={c.id}>
            <td>{c.name}{c.note?<small className="caption">{c.note}</small>:null}</td>
            <td>{c.minEach}</td>
            <td>{c.qtyPer}</td>
            <td>{c.scalesBy}</td>
            <td><input type="checkbox" checked={R.included(c)} onChange={e=>setOv(c.id,e.target.checked)}/></td>
            <td>{r.qty.toFixed(2)}</td><td>{r.min.toFixed(1)}</td><td>{r.hrs.toFixed(2)}</td>
          </tr>})}</tbody>
          <tfoot><tr><td colSpan={7}><b>{g.name} total</b></td><td><b>{ghrs.toFixed(2)}</b></td></tr></tfoot>
        </table>
      </div>})}
      <h2>Total: {R.totalHrs.toFixed(2)} hours</h2>
      <div className="form4">
        <Field label="Shop hours per day"><input type="number" value={est.shopHours} onChange={e=>put('shopHours',e.target.value)}/></Field>
        <Field label="Workers on job"><input type="number" value={est.workers} onChange={e=>put('workers',e.target.value)}/></Field>
        <p className="notice">Est. shop days: <b>{R.shopDays.toFixed(2)}</b></p>
        <p className="notice">Est. calendar days: <b>{R.calDays.toFixed(2)}</b></p>
      </div>
    </section>
    </>}
  </main>;
}

function Preview({doc,go,expenses}){const B=useContext(Co);
  const t=sum(doc),isInv=doc.type==='Invoice';
  const receipts=isInv?(expenses||[]).filter(e=>e.invoiceId===doc.id&&e.attachReceipt&&e.receipt):[];
  return <main className="preview"><div className="bar"><button onClick={()=>go('edit')}>← Back to edit</button><PdfButtons name={`${doc.type} ${doc.number}`} client={doc.customer.name} to={doc.customer.email} subject={`${B.name} ${doc.type} #${doc.number}`} body={`Hello ${doc.customer.name||''},\n\nAttached is ${doc.type} #${doc.number} for ${money(t.total)}${isInv?` (balance due ${money(t.balance)})`:''}.\n\nThank you,\n${B.name}\n${B.phone}`}/></div>
    <article className="paper">
      <div className="paperHead"><div>{B.logo&&<img className="plogo" src={B.logo} alt=""/>}<h1>{B.name}</h1><p>{B.address}<br/>{B.phone} · {B.email}</p></div>
        <div><h2>{doc.type}</h2><b>#{doc.number}</b><p>Date: {fd(doc.date)}{doc.due&&<><br/>{isInv?'Due':'Valid until'}: {fd(doc.due)}</>}</p></div></div>
      <div className="bill"><h3>Bill To</h3><CustHead c={doc.customer}/><p>{doc.customer.address}<br/>{doc.customer.phone}<br/>{doc.customer.email}</p>{doc.job&&<p><b>Job location:</b> {doc.job}</p>}</div>
      <table><thead><tr><th>Category</th><th>Description</th><th>Qty.</th><th>Rate</th><th>Amount</th></tr></thead><tbody>
        {doc.items.map(x=><tr key={x.id}><td>{x.category}</td><td>{x.description}</td><td>{x.qty}</td><td>{money(x.rate)}</td><td>{money(x.qty*x.rate)}</td></tr>)}</tbody></table>
      <div className="space"/>
      <div className="paperBottom"><div><h3>Notes</h3><p>{doc.notes}</p><h3>Terms</h3><p>{termsFor(doc)}</p>{isInv&&(B.payInstructions||B.payQr||(B.payLinkEnabled&&B.payLinkUrl))&&<><h3>How to pay</h3><p style={{whiteSpace:'pre-line'}}>{B.payInstructions}</p>{B.payQr&&<img className="pqr" src={B.payQr} alt="Payment QR code"/>}{B.payLinkEnabled&&B.payLinkUrl&&<p><a className="paylink" href={B.payLinkUrl} onClick={e=>{e.preventDefault();api.openLink(B.payLinkUrl)}}>Pay now: {B.payLinkUrl}</a></p>}</>}
        {isInv&&doc.payments.length>0&&<><h3>Payments received</h3><table className="pays"><tbody>{doc.payments.map(p=><tr key={p.id}><td>{fd(p.date)}</td><td>{p.method}</td><td>{p.reference}</td><td>{money(p.amount)}</td></tr>)}</tbody></table></>}</div>
        <Totals doc={doc} t={t} paidLabel="Paid"/></div>
      <footer>{B.name} · {B.address} · {B.phone} · {B.email}</footer>
    </article>
    {receipts.map((e,i)=><article key={e.id} className="paper receiptPage">{i===0&&<h1>Receipts:</h1>}<img className="receiptImg" src={e.receipt} alt="Receipt"/></article>)}
    </main>;
}

const blankExpense=()=>({_new:true,id:uid(),date:today(),vendor:'',category:'Materials',description:'',amount:'',invoiceId:'',markup:true,method:'',reference:'',notes:''});
function Finance({docs,expenses,saveDocs,saveExpenses,employees,payroll:allPay,update,isOwner,trashIt,log,company,mileage,timeEntries,workOrders,projects,purchaseOrders,suppliers,ask,clearAsk}){const payroll=isOwner?allPay:[];
  const[tab,setTabRaw]=useState(NAV.restore?NAV.fin:'overview'),setTab=t=>{NAV.fin=t;setTabRaw(t)},[draft,setDraft]=useState(null),[period,setPeriod]=useState(today().slice(0,7));
  useEffect(()=>{if(!ask)return;const m={expense:'expenses',trip:'mileage',pay:'payroll'};if(m[ask.type])setTab(m[ask.type]);if(ask.type==='expense'){setDraft(blankExpense());clearAsk()}},[ask]);
  const invoices=useMemo(()=>docs.filter(d=>d.type==='Invoice'),[docs]);
  const{inv,issued,paid,spent}=useMemo(()=>monthStats(docs,expenses,period),[docs,expenses,period]);
  const ex=useMemo(()=>expenses.filter(e=>e.date.startsWith(period)),[expenses,period]);
  const owed=invoices.reduce((a,d)=>a+sum(d).balance,0),tax=inv.reduce((a,d)=>a+sum(d).tax,0);
  const saveExpense=e0=>{
    const{_new,...e}=e0;
    let all=expenses.some(x=>x.id===e.id)?expenses.map(x=>x.id===e.id?e:x):[e,...expenses];
    if(e.invoiceId&&!e.billedToInvoice){
      const target=docs.find(d=>d.id===e.invoiceId);
      if(target){
        const price=Number(((Number(e.amount)||0)*(e.markup===false?1:1.2)).toFixed(2));
        const line={id:uid(),category:e.category||'Expense',description:e.description||'Expense',qty:1,rate:price,linkedExpenseId:e.id};
        saveDocs(docs.map(d=>d.id===target.id?{...d,items:[...d.items,line]}:d));
        all=all.map(x=>x.id===e.id?{...x,billedToInvoice:true,billedPrice:price}:x);
      }
    }
    update({expenses:all,...(e.vendor?{suppliers:addVendor({name:e.vendor},suppliers||[])}:{}),...log(`Saved expense ${e.vendor||e.category} ${money(e.amount)}`)});setDraft(null);
  };
  const removeExpense=e=>{
    if(!hpfConfirm('Delete this expense? Any invoice line already billed for it stays on the invoice.'))return;
    update({expenses:expenses.filter(x=>x.id!==e.id),...trashIt('expense',e,`Expense ${e.vendor||e.category} ${money(e.amount)}`),...log(`Deleted expense ${e.vendor||e.category}`)});
  };
  const tabBtn=(k,l)=><button className={tab===k?'active':''} onClick={()=>setTab(k)}>{l}</button>;
  return <main>
    <div className="bar"><div><p>FINANCIAL TRACKING</p><h1>Money overview</h1></div><input type="month" value={period} onChange={e=>setPeriod(e.target.value)}/></div>
    <div className="tabs">{tabBtn('overview','Overview')}{tabBtn('expenses','Expenses')}{tabBtn('receivables','Receivables')}{tabBtn('payments','Payments Received')}{tabBtn('mileage','Mileage')}{isOwner&&tabBtn('jobs','Job Profit')}{isOwner&&tabBtn('payroll','Payroll')}{isOwner&&tabBtn('reports','Reports')}</div>
    {tab==='overview'&&<Overview docs={docs} expenses={expenses} payroll={payroll} period={period} isOwner={isOwner} pct={company.taxPct}/>}
    {tab==='expenses'&&<Expenses entries={ex} docs={docs} draft={draft} setDraft={setDraft} save={saveExpense} remove={removeExpense}/>}{tab==='expenses'&&<ExpCharts rows={ex} all={expenses} period={period}/>}
    {tab==='receivables'&&<Receivables inv={invoices}/>}
    {tab==='payments'&&<PaymentHistory inv={invoices} period={period}/>}{tab==='reports'&&isOwner&&<Reports docs={docs} expenses={expenses} payroll={allPay} mileage={mileage} company={company} employees={employees} timeEntries={timeEntries} workOrders={workOrders} projects={projects}/>}{tab==='mileage'&&<Mileage mileage={mileage} update={update} company={company} period={period} ask={ask} clearAsk={clearAsk}/>}{tab==='jobs'&&isOwner&&<JobProfit docs={docs} expenses={expenses} workOrders={workOrders} entries={timeEntries} year={period.slice(0,4)} employees={employees} projects={projects} purchaseOrders={purchaseOrders}/>}{tab==='payroll'&&isOwner&&<Payroll employees={employees} payroll={allPay} update={update} period={period} entries={timeEntries} ask={ask} clearAsk={clearAsk}/>}
  </main>;
}
function Overview({docs,expenses,payroll,period,isOwner,pct}){
  const s=monthStats(docs,expenses,period),pay=payOf(payroll,period),invs=docs.filter(d=>d.type==='Invoice');
  const owed=invs.reduce((a,d)=>a+sum(d).balance,0),tax=s.inv.reduce((a,d)=>a+sum(d).tax,0),net=s.paid-s.spent-pay;
  const names=['Invoiced','Payments received','Expenses','Payroll'].slice(0,isOwner?4:3);
  const trend=lastMonths(period).map(m=>{const t=monthStats(docs,expenses,m),v=[t.issued,t.paid,t.spent];if(isOwner)v.push(payOf(payroll,m));return{label:MON[+m.slice(5)-1],v}});
  return <><section className="metrics"><Metric value={money(s.issued)} label="Invoices issued"/><Metric value={money(s.paid)} label="Payments received"/><Metric value={money(owed)} label="Outstanding receivables (all time)"/><Metric value={money(s.spent)} label="Expenses"/>{isOwner&&<Metric value={money(pay)} label="Payroll (gross pay)"/>}<Metric value={money(net)} label={isOwner?'Net cash after expenses & payroll':'Net cash after expenses'}/><Metric value={money(tax)} label="Sales tax on invoices issued"/></section>
    <div className="split"><IncomeCosts issued={s.issued} paid={s.paid} spent={s.spent} pay={pay} show={isOwner} pct={pct}/>
    <section className="card"><h2>Last 6 months</h2><Lines data={trend} names={names}/></section></div></>;
}
function IncomeCosts({issued,paid,spent,pay,show,pct}){
  return <section className="panel summary"><h2>Income & costs</h2><div className="rows">
    <p><span>Invoice total</span><b>{money(issued)}</b></p>
    <p><span>Payments received</span><b>{money(paid)}</b></p>
    <p><span>Business expenses</span><b>{money(spent)}</b></p>
    {show&&<p><span>Payroll (gross pay)</span><b>{money(pay)}</b></p>}
    <p className="net"><span>Net cash</span><b>{money(paid-spent-(show?pay:0))}</b></p>{show&&<p className="caption">Suggested tax set-aside ({pct}% of net): <b>{money(Math.max(0,paid-spent-pay)*(+pct||0)/100)}</b></p>}</div></section>;
}
function Lines({data,names}){
  const W=620,H=230,L=70,R=16,T=14,Bm=44,pw=W-L-R,ph=H-T-Bm;
  const vals=data.flatMap(d=>d.v),mx=niceMax(Math.max(1,...vals)),mnr=Math.min(0,...vals),mn=mnr<0?-niceMax(-mnr):0,rng=mx-mn,ticks=[0,1,2,3,4].map(i=>mn+rng*i/4);
  const X=i=>L+(data.length>1?pw*i/(data.length-1):pw/2),Y=v=>T+ph-(v-mn)/rng*ph;
  return <div className="chart"><svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label={names.join(', ')+' by month'}>
    {ticks.map(t=><g key={t}><line x1={L} x2={W-R} y1={Y(t)} y2={Y(t)} stroke="var(--line)"/><text x={L-8} y={Y(t)+4} textAnchor="end">{usd0(t)}</text></g>)}
    {mn<0&&<line x1={L} x2={W-R} y1={Y(0)} y2={Y(0)} stroke="var(--axis)" strokeDasharray="4 3"/>}<line x1={L} x2={L} y1={T} y2={T+ph} stroke="var(--axis)"/><line x1={L} x2={W-R} y1={T+ph} y2={T+ph} stroke="var(--axis)"/>
    {data.map((d,i)=><g key={i}><line x1={X(i)} x2={X(i)} y1={T+ph} y2={T+ph+4} stroke="var(--axis)"/><text x={X(i)} y={T+ph+18} textAnchor="middle">{d.label}</text></g>)}
    <text x={L+pw/2} y={H-6} textAnchor="middle" className="axt">Month</text>
    <text transform={`translate(12 ${T+ph/2}) rotate(-90)`} textAnchor="middle" className="axt">Dollars</text>
    {names.map((n,j)=><g key={n}><polyline fill="none" stroke={CC[j]} strokeWidth="2.5" strokeLinejoin="round" points={data.map((d,i)=>`${X(i)},${Y(d.v[j])}`).join(' ')}/>
      {data.map((d,i)=><circle key={i} cx={X(i)} cy={Y(d.v[j])} r="4" fill="var(--surface)" stroke={CC[j]} strokeWidth="2.5"><title>{n} {d.label}: {money(d.v[j])}</title></circle>)}</g>)}
  </svg><div className="legend">{names.map((n,j)=><span key={n}><i style={{background:CC[j]}}/>{n}</span>)}</div></div>;
}
function HBars({rows,color}){
  const mx=niceMax(Math.max(1,...rows.map(r=>r.v)));
  return <><div className="hbars">{rows.map(r=><div key={r.label}><span>{r.label}</span><div><i style={{width:r.v/mx*100+'%',background:r.color||color}}/></div><b>{money(r.v)}</b></div>)}</div><div className="hscale"><span>$0</span><span>{usd0(mx/2)}</span><span>{usd0(mx)}</span></div></>;
}
const group=(items,key,val)=>{const m={};items.forEach(x=>{m[key(x)]=(m[key(x)]||0)+(+val(x)||0)});return Object.entries(m).map(([label,v])=>({label,v})).sort((a,b)=>b.v-a.v)};
function ExpCharts({rows,all,period}){
  const trend=lastMonths(period).map(m=>({label:MON[+m.slice(5)-1],v:[all.filter(e=>e.date.startsWith(m)).reduce((a,e)=>a+(+e.amount||0),0)]}));
  return <><section className="card chartCard"><h2>Expenses, last 6 months</h2><Lines data={trend} names={['Expenses']}/></section>
    {rows.length>0&&<section className="card chartCard"><h2>This month by category</h2><HBars rows={group(rows,e=>e.category,e=>e.amount)} color="#FF5910"/></section>}</>;
}
function Payroll({employees,payroll,update,period,entries,ask,clearAsk}){
  const[run,setRun]=useState(null);
  useEffect(()=>{if(ask&&ask.type==='pay'){if(!employees.length)hpfAlert('Add an employee first (Employees page).');else setRun(emptyRun());clearAsk()}},[ask]);
  const rows=payroll.filter(p=>p.date.startsWith(period)).sort((a,b)=>a.date<b.date?1:-1);
  const T=rows.reduce((a,p)=>({g:a.g+(+p.gross||0),w:a.w+(+p.withheld||0),n:a.n+(+p.net||0)}),{g:0,w:0,n:0});
  const nameOf=id=>employees.find(e=>e.id===id)?.name||'Removed employee';
  const clockHrs=id=>Number(entries.filter(t=>t.employeeId===id&&eh(t)&&t.date.startsWith(period)).reduce((a,t)=>a+eh(t),0).toFixed(2));
  const setR=(k,v)=>{const n={...run,[k]:v},e=employees.find(x=>x.id===n.employeeId);if(e&&(k==='employeeId'||k==='hours'))n.gross=e.type==='Hourly'?Number(((+n.hours||0)*(+e.rate||0)).toFixed(2)):e.rate;setRun(n)};
  const saveRun=()=>{if(!run.employeeId)return;const wh=Number(((+run.gross||0)*(+run.withheldPct||0)/100).toFixed(2)),r={...run,withheld:wh,net:Number(((+run.gross||0)-wh).toFixed(2))};update({payroll:payroll.some(p=>p.id===r.id)?payroll.map(p=>p.id===r.id?r:p):[r,...payroll]});setRun(null)};
  const trend=lastMonths(period).map(m=>({label:MON[+m.slice(5)-1],v:[payOf(payroll,m),payOf(payroll,m,'net')]}));
  const emptyRun=()=>({id:uid(),date:today(),employeeId:employees[0]?.id||'',hours:'',gross:employees[0]?.type==='Salary'?employees[0].rate:'',withheldPct:'',notes:''});
  return <>
    <p className="notice">Withholding is whatever you enter. It is not calculated here. Payroll cost counts gross pay only, so employer-side taxes are not included.</p>
    {!employees.length&&<p className="notice">No employees yet. Use + Employee in the left column to add one.</p>}
    <div className="bar chartCard"><h2>Pay records</h2></div>
    {run&&<section className="expense"><div className="form4"><Field label="Employee"><select value={run.employeeId} onChange={e=>setR('employeeId',e.target.value)}>{employees.map(e=><option key={e.id} value={e.id}>{e.name}</option>)}</select></Field><Field label="Pay date"><input type="date" value={run.date} onChange={e=>setR('date',e.target.value)}/></Field><Field label="Hours (hourly)"><input type="number" step=".25" value={run.hours} onChange={e=>setR('hours',e.target.value)}/><button type="button" className="text" onClick={()=>setR('hours',clockHrs(run.employeeId))}>Use time clock: {clockHrs(run.employeeId)} h this month</button></Field><Field label="Gross pay"><input type="number" step=".01" value={run.gross} onChange={e=>setR('gross',e.target.value)}/></Field></div>
      <div className="form4"><Field label="Withholding / deductions (%)"><input type="number" step=".01" min="0" max="100" value={run.withheldPct} onChange={e=>setR('withheldPct',e.target.value)}/></Field><Field label="Net pay"><input readOnly value={money((+run.gross||0)*(1-(+run.withheldPct||0)/100))}/></Field><Field label="Notes"><input value={run.notes} onChange={e=>setR('notes',e.target.value)}/></Field></div>
      <div className="actions"><button onClick={()=>setRun(null)}>Cancel</button><button className="orange" onClick={saveRun}>Save pay record</button></div></section>}
    <section className="metrics"><Metric value={money(T.g)} label="Gross pay this month"/><Metric value={money(T.w)} label="Withheld this month"/><Metric value={money(T.n)} label="Net pay this month"/></section>
    <section className="panel"><table><thead><tr><th>Date</th><th>Employee</th><th>Hours</th><th>Gross</th><th>Withheld (%)</th><th>Net</th><th></th></tr></thead><tbody>{rows.map(p=><tr key={p.id}><td>{fd(p.date)}</td><td>{nameOf(p.employeeId)}</td><td>{p.hours||'—'}</td><td>{money(p.gross)}</td><td>{money(p.withheld)}{p.withheldPct?` (${p.withheldPct}%)`:''}</td><td>{money(p.net)}</td><td><button className="text" onClick={()=>setRun({...p,withheldPct:p.withheldPct??(+p.gross?+(p.withheld/p.gross*100).toFixed(2):'')})}>Edit</button><button className="text danger" onClick={()=>{if(hpfConfirm('Delete this pay record?'))update({payroll:payroll.filter(x=>x.id!==p.id)})}}>Delete</button></td></tr>)}</tbody></table>{!rows.length&&<div className="empty">No pay recorded in this period.</div>}</section>
    <section className="card chartCard"><h2>Gross vs. net pay, last 6 months</h2><Lines data={trend} names={['Gross pay','Net pay']}/></section>
    {rows.length>0&&<section className="card chartCard"><h2>Gross pay by employee</h2><HBars rows={group(rows,p=>nameOf(p.employeeId),p=>p.gross)} color="var(--c0)"/></section>}</>;
}
function Settings({data,update,user,applyData,folder,logout,restore,isOwner}){
  const[co,setCo]=useState(data.company),[nu,setNu]=useState({name:'',username:'',role:'Staff',pw:''}),[rp,setRp]=useState(null),[del,setDel]=useState(null),[bk,setBk]=useState({folder:'',files:[]}),[pl,setPl]=useState(null),[rk,setRk]=useState(''),[tab,setTab]=useState('general'),[msg,setMsg]=useState(''),[upd,setUpd]=useState({state:'idle'});
  const flash=t=>{setMsg(t);setTimeout(()=>setMsg(''),5000)};
  const{docs,expenses}=data;
  useEffect(()=>{if(isOwner)api.backups().then(setBk)},[]);
  useEffect(()=>api.onUpdateStatus(s=>setUpd(s)),[]);
  const UPD_LABEL={idle:'',checking:'Checking for updates…',available:'An update is available and is downloading…',none:'You have the latest version.',downloading:`Downloading update… ${upd.percent||0}%`,ready:'Update downloaded. Restart the app to install it.',error:`Could not check for updates: ${upd.message||'unknown error'}`};
  const COL={doc:'docs',wo:'workOrders',client:'clients',expense:'expenses',employee:'employees',project:'projects',po:'purchaseOrders',rfq:'rfqs',rfi:'rfis',supplier:'suppliers',part:'parts'},KIND={doc:'Document',wo:'Work order',client:'Client',expense:'Expense',employee:'Employee',project:'Project',po:'Purchase order',rfq:'RFQ',rfi:'RFI',supplier:'Supplier',part:'Part'};
  const savePl=()=>{if(!pl.description)return;update({priceList:data.priceList.some(x=>x.id===pl.id)?data.priceList.map(x=>x.id===pl.id?pl:x):[...data.priceList,pl]});setPl(null)};
  const newRecovery=async()=>{if(data.recovery&&!hpfConfirm('This replaces the old recovery key. Continue?'))return;const r=await makeRecovery();update({recovery:r.rec});setRk(r.key)};
  const restoreTrash=t=>update({[COL[t.kind]]:[t.item,...data[COL[t.kind]]],trash:data.trash.filter(x=>x.id!==t.id)});
  const restoreBackup=async n=>{const d=await api.readBackup(n);if(d&&hpfConfirm(`Replace all current invoices, clients, expenses and other records with the ${n.slice(21,31)} backup? User accounts are kept.`)){restore(d);flash('Backup restored.')}};
  const exportData=()=>{
    const blob=new Blob([JSON.stringify({docs,expenses,employees:data.employees,payroll:data.payroll,workOrders:data.workOrders,clients:data.clients,projects:data.projects,purchaseOrders:data.purchaseOrders,rfqs:data.rfqs,rfis:data.rfis,suppliers:data.suppliers,parts:data.parts,boms:data.boms,invTx:data.invTx,reservations:data.reservations,tasks:data.tasks,company:data.company},null,2)],{type:'application/json'});
    const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=`handy-paper-forces-backup-${today()}.json`;a.click();URL.revokeObjectURL(a.href);
  };
  const importData=e=>{
    const f=e.target.files[0];if(!f)return;
    f.text().then(t=>{
      try{const data=JSON.parse(t);if(!Array.isArray(data.docs)||!Array.isArray(data.expenses))throw 0;
        if(hpfConfirm('Replace all current documents and expenses with this backup?'))restore(data)}
      catch{hpfAlert('That file is not a valid Handy Paper Forces backup.')}
    });e.target.value='';
  };
  const wipe=()=>{update({docs:[],expenses:[],employees:[],payroll:[],workOrders:[],clients:[],trash:[],mileage:[],timeEntries:[],recurring:[],projects:[],purchaseOrders:[],rfqs:[],rfis:[],suppliers:[],parts:[],boms:[],invTx:[],reservations:[],tasks:[]});setDel(null);flash('Database deleted. Users and company information were kept.')};
  const addUser=async()=>{const un=nu.username.trim().toLowerCase();
    if(!nu.name||!un)return flash('Enter a name and username.');
    if(nu.pw.length<6)return flash('Password must be at least 6 characters.');
    if(data.users.some(u=>u.username===un))return flash('That username is taken.');
    update({users:[...data.users,await makeUser(nu.name,un,nu.role,nu.pw)]});setNu({name:'',username:'',role:'Staff',pw:''});flash('User added.')};
  const resetPw=async()=>{if(rp.pw.length<6)return flash('Password must be at least 6 characters.');const salt=uid();update({users:data.users.map(u=>u.id===rp.id?{...u,salt,hash:''}:u)});const hash=await hashPw(rp.pw,salt);update({users:data.users.map(u=>u.id===rp.id?{...u,salt,hash}:u)});setRp(null);flash('Password changed.')};
  const removeUser=u=>{if(u.id===user.id)return flash('You cannot remove the account you are signed in with.');if(hpfConfirm(`Remove ${u.name}?`))update({users:data.users.filter(x=>x.id!==u.id)})};
  const changeFolder=async()=>{const r=await api.pick();if(!r)return;
    if(r.exists){if(!hpfConfirm('This folder already has Handy Paper Forces data. Switch to it? You will be signed out. Your current data stays in the old folder.'))return;const d=await api.use(r.folder,false);applyData(d.data,d.folder);logout()}
    else{const d=await api.use(r.folder,true,data);applyData(d.data,d.folder);flash('Data copied to the new folder. It is now stored there.')}};
  const c=k=>e=>setCo({...co,[k]:e.target.value});
  return <main><div className="bar"><div><p>SETTINGS</p><h1>Settings</h1></div></div>{msg&&<p className="notice">{msg}</p>}
{msg&&<p className="notice">{msg}</p>}
    {isOwner&&<div className="tabs">{[['general','General'],['users','Users'],['data','Data & backups'],['prices','Price list'],['activity','Activity']].map(([k,l])=><button key={k} className={tab===k?'active':''} onClick={()=>setTab(k)}>{l}</button>)}</div>}
    {(tab==='general'||!isOwner)&&<><section className="card"><h2>Appearance</h2><Field label="Theme"><ThemePick/></Field><Field label="Auto-lock after inactivity (this computer)"><select defaultValue={localStorage.getItem('hpf_lock')||'0'} onChange={e=>localStorage.setItem('hpf_lock',e.target.value)}><option value="0">Never</option><option value="5">5 minutes</option><option value="15">15 minutes</option><option value="30">30 minutes</option><option value="60">1 hour</option></select></Field><p className="caption">System follows your Windows light or dark setting. This choice applies on this computer only.</p></section></>}
    {isOwner&&tab==='general'&&<><section className="card"><h2>Company information</h2><div className="twos"><Field label="Company name"><input value={co.name} onChange={c('name')}/></Field><Field label="Phone"><input value={co.phone} onChange={c('phone')}/></Field></div><div className="twos"><Field label="Address"><input value={co.address} onChange={c('address')}/></Field><Field label="Email"><input value={co.email} onChange={c('email')}/></Field></div><div className="twos"><Field label="Tax set-aside (% of net cash)"><input type="number" value={co.taxPct} onChange={c('taxPct')}/></Field><Field label="Mileage rate ($ per mile)"><input type="number" step=".01" value={co.mileageRate} onChange={c('mileageRate')}/></Field></div><div className="twos"><Field label="Job labor rate: first person on a job ($/hr)"><input type="number" step=".01" value={co.laborRate1} onChange={c('laborRate1')}/></Field><Field label="Job labor rate: each additional person ($/hr)"><input type="number" step=".01" value={co.laborRate2} onChange={c('laborRate2')}/></Field></div><p className="caption">Job labor rates apply to time charged to projects and work orders. Payroll always uses the hourly rate on the employee's record.</p>
      <Field label="Payment instructions (printed on invoices)"><textarea value={co.payInstructions||''} onChange={c('payInstructions')} placeholder="Zelle: ...  Venmo: ...  Checks payable to: ..."/></Field>
      <div className="twos"><Field label="Company logo"><input type="file" accept="image/*" onChange={async e=>{const f=e.target.files[0];if(f)setCo({...co,logo:await readImage(f,400)})}}/></Field><Field label="Payment QR code image"><input type="file" accept="image/*" onChange={async e=>{const f=e.target.files[0];if(f)setCo({...co,payQr:await readImage(f,400)})}}/></Field></div>
      <div className="thumbs">{co.logo&&<figure><img src={co.logo}/><figcaption><button className="text danger" onClick={()=>setCo({...co,logo:''})}>Remove logo</button></figcaption></figure>}{co.payQr&&<figure><img src={co.payQr}/><figcaption><button className="text danger" onClick={()=>setCo({...co,payQr:''})}>Remove QR</button></figcaption></figure>}</div>
      <h2>Online payment link</h2>
      <p className="caption">Off by default. When on, invoices show a "Pay now" link (on screen and in the PDF) pointing at a payment link you create yourself — a Stripe Payment Link, a PayPal.me link, a Square link, etc. This app doesn't process payments or know whether it was paid; you still record the payment yourself once it comes in.</p>
      <label className="check"><input type="checkbox" checked={!!co.payLinkEnabled} onChange={e=>setCo({...co,payLinkEnabled:e.target.checked})}/>Show a "Pay now" link on invoices</label>
      <Field label="Payment link URL"><input value={co.payLinkUrl||''} onChange={c('payLinkUrl')} placeholder="https://buy.stripe.com/... or https://paypal.me/..."/></Field>
      <h2>Shop hours</h2>
      <p className="caption">Used to schedule project tasks: a task's length is automatically split across only these working hours and days (crossing nights, weekends and days off instead of counting them as work time), and moving or resizing one task automatically pushes every task that depends on it to keep the schedule consistent.</p>
      <label className="check"><input type="checkbox" checked={!!co.shopHours.enabled} onChange={e=>setCo({...co,shopHours:{...co.shopHours,enabled:e.target.checked}})}/>Schedule tasks within shop hours</label>
      <div className="twos"><Field label="Shop opens"><input type="time" value={co.shopHours.start} onChange={e=>setCo({...co,shopHours:{...co.shopHours,start:e.target.value}})}/></Field><Field label="Shop closes"><input type="time" value={co.shopHours.end} onChange={e=>setCo({...co,shopHours:{...co.shopHours,end:e.target.value}})}/></Field></div>
      <Field label="Working days">{['Sun','Mon','Tue','Wed','Thu','Fri','Sat'].map((d,i)=><label key={d} className="check" style={{marginRight:10}}><input type="checkbox" checked={!!co.shopHours.days[i]} onChange={e=>{const days=co.shopHours.days.slice();days[i]=e.target.checked;setCo({...co,shopHours:{...co.shopHours,days}})}}/>{d}</label>)}</Field>
      <button className="orange add" onClick={()=>{update({company:co});flash('Company information saved. New invoices and previews use it.')}}>Save company information</button></section></>}
    {isOwner&&tab==='users'&&<><section className="card chartCard"><h2>Users & sharing</h2><table><thead><tr><th>Name</th><th>Username</th><th>Role</th><th></th></tr></thead><tbody>{data.users.map(u=><tr key={u.id}><td>{u.name}</td><td>{u.username}</td><td>{u.role}</td><td><button className="text" onClick={()=>setRp({id:u.id,pw:''})}>Reset password</button><button className="text danger" onClick={()=>removeUser(u)}>Remove</button></td></tr>)}</tbody></table>
      {rp&&<div className="adds"><input type="password" placeholder="New password" value={rp.pw} onChange={e=>setRp({...rp,pw:e.target.value})}/><button className="orange" onClick={resetPw}>Save password</button><button onClick={()=>setRp(null)}>Cancel</button></div>}
      <h2 style={{marginTop:22}}>Add a user</h2><p className="caption">Owners see everything. Staff can use invoices, estimates and expenses, but not payroll or settings.</p>
      <div className="form4"><Field label="Name"><input value={nu.name} onChange={e=>setNu({...nu,name:e.target.value})}/></Field><Field label="Username"><input value={nu.username} onChange={e=>setNu({...nu,username:e.target.value})}/></Field><Field label="Role"><select value={nu.role} onChange={e=>setNu({...nu,role:e.target.value})}><option>Staff</option><option>Owner</option></select></Field><Field label="Password"><input type="password" value={nu.pw} onChange={e=>setNu({...nu,pw:e.target.value})}/></Field></div><button className="orange add" onClick={addUser}>Add user</button></section><section className="card chartCard"><h2>Owner recovery key</h2><p className="caption">{data.recovery?'A recovery key is set. Use it on the sign-in screen if an owner forgets their password.':'No recovery key yet. Create one so a forgotten owner password can be reset.'}</p>{rk&&<><p className="reckey">{rk}</p><p className="notice">Write this down now. It will not be shown again.</p></>}<button className="add" onClick={newRecovery}>{data.recovery?'Create a new recovery key':'Create recovery key'}</button></section></>}
    {isOwner&&tab==='data'&&<><section className="card chartCard"><h2>App updates</h2><p className="caption">Checks for a newer version and installs it automatically in the background. Version {BETA}.</p>
      <div className="actions"><button className="orange" onClick={async()=>{setUpd({state:'checking'});await api.checkForUpdate()}}>Check for updates</button>{upd.state==='ready'&&<button onClick={()=>api.installUpdate()}>Restart & install now</button>}</div>
      {upd.state!=='idle'&&<p className="caption" style={{marginTop:10}}>{UPD_LABEL[upd.state]||''}</p>}</section>
    <section className="card chartCard"><h2>Data storage</h2><p className="caption">Current folder: <b>{folder}</b></p><p>Put the folder in OneDrive, Dropbox or a network share so other people can sign in from their computers. Everyone points the app at the same folder. The app reloads when you return to its window. If two people edit at the same moment, the last save wins.</p><div className="actions"><button className="orange" onClick={changeFolder}>Change storage location</button><button onClick={async()=>{const r=await api.load();if(r.data){applyData(r.data);flash('Reloaded.')}}}>Reload from folder</button></div></section><section className="card chartCard"><h2>Automatic backups</h2><p className="caption">A backup is saved each day you use the app. The last 30 are kept. Folder: <b>{bk.folder}</b></p><p>Point this at another drive or a cloud-synced folder so a copy survives if this computer fails.</p>
      <div className="actions"><button className="orange" onClick={async()=>{setBk(await api.backupNow(data));flash('Backup saved.')}}>Back up now</button><button onClick={async()=>{const r=await api.pickBackup();if(r)setBk(r)}}>Change backup folder</button></div>
      <table><thead><tr><th>Backup</th><th>Saved</th><th>Size</th><th></th></tr></thead><tbody>{bk.files.slice(0,10).map(f=><tr key={f.name}><td>{f.name.slice(21,31)}</td><td>{new Date(f.mtime).toLocaleString()}</td><td>{Math.max(1,Math.round(f.size/1024))} KB</td><td><button className="text" onClick={()=>restoreBackup(f.name)}>Restore</button></td></tr>)}</tbody></table>{!bk.files.length&&<div className="empty">No backups yet.</div>}</section><section className="card chartCard"><h2>Data backup</h2><div className="actions"><button onClick={exportData}>Back up data</button><label className="add">Restore backup<input type="file" accept="application/json" hidden onChange={importData}/></label></div>
      <h2 style={{marginTop:22}}>Delete database</h2><p className="caption">Permanently deletes all invoices, estimates, work orders, clients, expenses and payroll records. User accounts and company information are kept. Back up first. This cannot be undone.</p>
      {del===null?<button className="add danger" onClick={()=>setDel('')}>Delete database…</button>:<div className="adds"><input placeholder="Type DELETE to confirm" value={del} onChange={e=>setDel(e.target.value)}/><button className="orange" disabled={del!=='DELETE'} onClick={wipe}>Permanently delete</button><button onClick={()=>setDel(null)}>Cancel</button></div>}</section><section className="card chartCard"><h2>Trash</h2><p className="caption">Deleted invoices, estimates, work orders, clients and expenses are kept here for 30 days.</p>
      <table><thead><tr><th>Item</th><th>Type</th><th>Deleted</th><th></th></tr></thead><tbody>{data.trash.map(t=><tr key={t.id}><td>{t.label}</td><td>{KIND[t.kind]}</td><td>{new Date(t.at).toLocaleDateString()}</td><td><button className="text" onClick={()=>restoreTrash(t)}>Restore</button><button className="text danger" onClick={()=>update({trash:data.trash.filter(x=>x.id!==t.id)})}>Delete forever</button></td></tr>)}</tbody></table>{!data.trash.length&&<div className="empty">Trash is empty.</div>}
      {data.trash.length>0&&<button className="add danger" onClick={()=>{if(hpfConfirm('Permanently delete everything in the trash?'))update({trash:[]})}}>Empty trash</button>}</section></>}
    {isOwner&&tab==='prices'&&<><section className="card chartCard"><h2>Price list</h2><p className="caption">Saved services and materials. Pick them on invoices and estimates with "From price list".</p>
      {pl&&<div className="form4"><Field label="Description"><input value={pl.description} onChange={e=>setPl({...pl,description:e.target.value})}/></Field><Field label="Category"><select value={pl.category} onChange={e=>setPl({...pl,category:e.target.value})}>{LINE_CATS.map(c=><option key={c}>{c}</option>)}</select></Field><Field label="Rate"><input type="number" step=".01" value={pl.rate} onChange={e=>setPl({...pl,rate:e.target.value})}/></Field><div className="actions" style={{alignItems:'end'}}><button onClick={()=>setPl(null)}>Cancel</button><button className="orange" onClick={savePl}>Save item</button></div></div>}
      <table><thead><tr><th>Item</th><th>Category</th><th>Rate</th><th></th></tr></thead><tbody>{data.priceList.map(x=><tr key={x.id}><td>{x.description}</td><td>{x.category}</td><td>{money(x.rate)}</td><td><button className="text" onClick={()=>setPl(x)}>Edit</button><button className="text danger" onClick={()=>update({priceList:data.priceList.filter(y=>y.id!==x.id)})}>Delete</button></td></tr>)}</tbody></table>
      <button className="add" onClick={()=>setPl({id:uid(),description:'',category:'Labor / Service',rate:''})}>+ Add item</button></section></>}
    {isOwner&&tab==='activity'&&<><section className="card chartCard"><h2>Activity log</h2><table><thead><tr><th>When</th><th>Who</th><th>What</th></tr></thead><tbody>{data.activity.slice(0,50).map(a=><tr key={a.id}><td>{new Date(a.at).toLocaleString()}</td><td>{a.user}</td><td>{a.text}</td></tr>)}</tbody></table>{!data.activity.length&&<div className="empty">Nothing recorded yet.</div>}</section></>}
  </main>;
}
function Expenses({entries,docs,draft,setDraft,save,remove}){
  const blankExpense=()=>({_new:true,id:uid(),date:today(),vendor:'',category:'Materials',description:'',amount:'',invoiceId:'',markup:true,method:'',reference:'',notes:''});
  return <><div className="bar"><h2>Expenses</h2></div>
    {draft&&<ExpenseEditor expense={draft} setExpense={setDraft} docs={docs} save={save} cancel={()=>setDraft(null)}/>}
    <section className="panel"><table><thead><tr><th>Date</th><th>Vendor</th><th>Category</th><th>Description</th><th>Invoice</th><th>Cost</th><th>Final Price</th><th></th></tr></thead><tbody>
      {entries.map(e=><tr key={e.id}><td>{fd(e.date)}</td><td>{e.vendor||'—'}</td><td>{e.category}</td><td>{e.description||'—'}{e.receipt&&' 📎'}</td><td>{docs.find(d=>d.id===e.invoiceId)?.number||'General'}</td><td>{money(e.amount)}</td><td>{e.billedToInvoice?money(e.billedPrice):'—'}</td>
        <td><button className="text" onClick={()=>setDraft(e)}>Edit</button><button className="text danger" onClick={()=>remove(e)}>Delete</button></td></tr>)}
    </tbody></table>{!entries.length&&<div className="empty">No expenses for this period.</div>}</section></>;
}
function ExpenseEditor({expense,setExpense,docs,save,cancel}){const[view,setView]=useState(null);
  const put=(k,v)=>setExpense({...expense,[k]:v});
  const marked=Number(((Number(expense.amount)||0)*1.2).toFixed(2));
  const atCost=Number(Number(expense.amount)||0).toFixed(2);
  return <section className="expense"><h2>{expense._new?'New expense':'Edit expense'}</h2>
    <div className="form4">
      <Field label="Date"><input type="date" value={expense.date} onChange={e=>put('date',e.target.value)}/></Field>
      <Field label="Vendor / store"><input list="hpf-vendors" value={expense.vendor} onChange={e=>put('vendor',e.target.value)}/></Field>
      <Field label="Category"><select value={expense.category} onChange={e=>put('category',e.target.value)}>{CATS.map(c=><option key={c}>{c}</option>)}</select></Field>
      <Field label="Cost"><input type="number" step=".01" value={expense.amount} onChange={e=>put('amount',e.target.value)}/></Field></div>
    <div className="form4">
      <Field label="Assign to invoice"><select value={expense.invoiceId} onChange={e=>put('invoiceId',e.target.value)} disabled={expense.billedToInvoice}><option value="">General business expense</option>{docs.filter(d=>d.type==='Invoice').map(d=><option key={d.id} value={d.id}>#{d.number} — {d.customer.name||'No customer'}</option>)}</select></Field>
      <Field label="Payment method"><select value={expense.method} onChange={e=>put('method',e.target.value)}><option value="">Not recorded</option>{METHODS.map(m=><option key={m}>{m}</option>)}</select></Field>
      <Field label="Reference"><input value={expense.reference} onChange={e=>put('reference',e.target.value)}/></Field>
      <Field label="Description"><input value={expense.description} onChange={e=>put('description',e.target.value)}/></Field></div>
    <ProjectPick value={expense.projectId} onChange={v=>put('projectId',v)}/><Field label="Notes"><textarea value={expense.notes} onChange={e=>put('notes',e.target.value)}/></Field><Field label="Receipt photo"><input type="file" accept="image/*" onChange={async e=>{const f=e.target.files[0];if(f)put('receipt',await readImage(f,1400))}}/></Field>{expense.receipt&&<div className="thumbs"><figure><img src={expense.receipt} onClick={()=>setView(expense.receipt)}/><figcaption><button className="text danger" onClick={()=>put('receipt','')}>Remove receipt</button></figcaption></figure></div>}{view&&<ImgView src={view} onClose={()=>setView(null)}/>}
    {expense.receipt&&expense.invoiceId&&<label className="check"><input type="checkbox" checked={!!expense.attachReceipt} onChange={e=>put('attachReceipt',e.target.checked)}/>Include this receipt image when the linked invoice is printed or exported as a PDF</label>}
    {expense.invoiceId&&!expense.billedToInvoice&&<label className="check"><input type="checkbox" checked={expense.markup!==false} onChange={e=>put('markup',e.target.checked)}/>Add 20% markup (uncheck to bill the customer at cost)</label>}
    {expense.invoiceId&&!expense.billedToInvoice&&<p className="notice">The customer invoice will get a new line showing only Category: <b>{expense.category}</b>, Description: <b>{expense.description||'Expense'}</b>, and final price: <b>{money(expense.markup!==false?marked:atCost)}</b>. Vendor{expense.markup!==false?', original cost and the markup':''} stay private in Financial Tracking.</p>}
    {expense.billedToInvoice&&<p className="notice">This expense was already billed to the linked invoice at {money(expense.billedPrice)}. Editing internal details will not add a duplicate invoice line.</p>}
    <div className="actions"><button onClick={cancel}>Cancel</button><button className="orange" onClick={()=>save(expense)}>Save expense</button></div></section>;
}
function ImgView({src,onClose}){return <div className="lightbox" onClick={onClose}><img src={src} alt=""/></div>}
function SignaturePad({onSave}){
  const ref=useRef(null),down=useRef(false),has=useRef(false);
  const pt=e=>{const r=ref.current.getBoundingClientRect();return[(e.clientX-r.left)*ref.current.width/r.width,(e.clientY-r.top)*ref.current.height/r.height]};
  return <div><canvas ref={ref} width="600" height="180" className="sigpad"
    onPointerDown={e=>{down.current=has.current=true;const c=ref.current.getContext('2d'),[x,y]=pt(e);c.lineWidth=2.5;c.lineCap='round';c.strokeStyle='#0f2a5e';c.beginPath();c.moveTo(x,y);ref.current.setPointerCapture(e.pointerId)}}
    onPointerMove={e=>{if(!down.current)return;const c=ref.current.getContext('2d'),[x,y]=pt(e);c.lineTo(x,y);c.stroke()}} onPointerUp={()=>{down.current=false}}/>
    <div className="adds"><button onClick={()=>{ref.current.getContext('2d').clearRect(0,0,600,180);has.current=false}}>Clear</button><button className="orange" onClick={()=>{if(has.current)onSave(ref.current.toDataURL('image/png'))}}>Save signature</button></div></div>;
}
function Recurring({recurring,update}){
  if(!recurring.length)return null;
  const set=(id,p)=>update({recurring:recurring.map(r=>r.id===id?{...r,...p}:r)});
  return <section className="panel chartCard"><h2>Recurring invoices</h2><p className="caption">A draft invoice is created automatically when the date arrives (checked each time the app opens).</p>
    <table><thead><tr><th>Customer</th><th>Repeat every</th><th>Next draft on</th><th>Active</th><th></th></tr></thead><tbody>{recurring.map(r=><tr key={r.id}><td>{r.name}</td>
      <td><select value={r.every} onChange={e=>set(r.id,{every:+e.target.value})}>{[1,2,3,6,12].map(n=><option key={n} value={n}>{n===1?'month':`${n} months`}</option>)}</select></td>
      <td><DateCell value={r.next} onCommit={v=>set(r.id,{next:v})}/></td><td><input type="checkbox" checked={r.active} onChange={e=>set(r.id,{active:e.target.checked})}/></td>
      <td><button className="text danger" onClick={()=>{if(hpfConfirm('Stop and delete this recurring invoice?'))update({recurring:recurring.filter(x=>x.id!==r.id)})}}>Delete</button></td></tr>)}</tbody></table></section>;
}
function TimeClock({employees,entries,workOrders,projects,docs,update,isOwner}){
  const[emp,setEmp]=useState(employees[0]?.id||''),[job,setJob]=useState(''),[man,setMan]=useState({date:today(),hours:''});
  const D={docs,workOrders,projects,employees},nameOf=id=>employees.find(e=>e.id===id)?.name||'Removed employee';
  const jf=()=>job.startsWith('wo:')?{woId:job.slice(3),projectId:''}:job.startsWith('pr:')?{woId:'',projectId:job.slice(3)}:{woId:'',projectId:''};
  const rate=id=>rateOf2(employees.find(x=>x.id===id));
  const clockIn=()=>{if(emp)update({timeEntries:[{id:uid(),employeeId:emp,...jf(),start:new Date().toISOString(),end:'',date:today(),hours:0,rate:0,at:Date.now()},...entries]})};
  const clockOut=t=>update({timeEntries:entries.map(x=>x.id===t.id?{...x,end:new Date().toISOString(),hours:Number(((Date.now()-new Date(x.start))/36e5).toFixed(4))}:x)});
  const addManual=()=>{if(emp&&+man.hours>0){update({timeEntries:[{id:uid(),employeeId:emp,...jf(),start:man.date+'T08:00:00',end:man.date+'T08:00:00',date:man.date,hours:+man.hours,rate:0,at:Date.now()},...entries]});setMan({...man,hours:''})}};
  const wk=addDays(today(),-6),weekRows=group(entries.filter(t=>t.date>=wk&&eh(t)),t=>nameOf(t.employeeId),t=>eh(t));
  const yr=today().slice(0,4),by={};entries.filter(t=>eh(t)>0&&(t.date||'').startsWith(yr)).forEach(t=>{const j=jobInfo(t,D),r=by[j.label]=by[j.label]||{label:j.label,project:j.project?.name||'—',hours:0,cost:0,people:new Set()};r.hours+=eh(t);r.cost+=eh(t)*entryRate(t,employees);r.people.add(t.employeeId)});
  const jobRows=Object.values(by).sort((a,b)=>b.hours-a.hours);
  const pick=<><Field label="Employee"><select value={emp} onChange={e=>setEmp(e.target.value)}>{employees.map(e=><option key={e.id} value={e.id}>{e.name}</option>)}</select></Field><Field label="Job (work order or project)"><select value={job} onChange={e=>setJob(e.target.value)}><option value="">No job</option><optgroup label="Work orders">{workOrders.filter(w=>w.status!=='Completed'&&w.status!=='Cancelled').map(w=><option key={w.id} value={'wo:'+w.id}>#{w.number} {w.customer.name}</option>)}</optgroup><optgroup label="Projects">{projects.filter(p=>p.status!=='Completed'&&p.status!=='Cancelled').map(p=><option key={p.id} value={'pr:'+p.id}>{p.name}</option>)}</optgroup></select></Field></>;
  return <main><div className="bar"><div><p>TIME CLOCK</p><h1>Hours worked</h1></div></div>
    {!employees.length?<p className="notice">No employees yet. An owner adds them with + Employee in the left column.</p>:<section className="card"><div className="form4">{pick}<div className="actions" style={{alignItems:'end'}}><button className="orange" onClick={clockIn}>Clock in</button></div></div>
      <h2 style={{marginTop:18}}>Add hours manually</h2><div className="form4"><Field label="Date"><input type="date" value={man.date} onChange={e=>setMan({...man,date:e.target.value})}/></Field><Field label="Hours"><input type="number" step=".25" value={man.hours} onChange={e=>setMan({...man,hours:e.target.value})}/></Field><div className="actions" style={{alignItems:'end'}}><button onClick={addManual}>Add hours</button></div></div><p className="caption">Hours are charged to the job chosen above, so they show up in that work order's and project's labor cost.</p></section>}
    {jobRows.length>0&&<section className="panel chartCard"><h2>Hours by work order / project · {yr}</h2><table><thead><tr><th>Job</th><th>Project</th><th>Employees</th><th>Hours</th>{isOwner&&<th>Labor cost</th>}</tr></thead><tbody>{jobRows.map(r=><tr key={r.label}><td><b>{r.label}</b></td><td>{r.project}</td><td>{r.people.size}</td><td>{r.hours.toFixed(2)}</td>{isOwner&&<td>{money(r.cost)}</td>}</tr>)}</tbody></table></section>}
    {weekRows.length>0&&<section className="card chartCard"><h2>Last 7 days</h2><div className="hbars">{weekRows.map(r=><div key={r.label}><span>{r.label}</span><div><i style={{width:Math.min(100,r.v/Math.max(...weekRows.map(x=>x.v))*100)+'%',background:'var(--c0)'}}/></div><b>{r.v.toFixed(2)} h</b></div>)}</div></section>}
    <section className="panel chartCard"><table><thead><tr><th>Date</th><th>Employee</th><th>Job</th><th>Hours</th>{isOwner&&<th>Labor cost</th>}<th></th></tr></thead><tbody>{entries.slice(0,60).map(t=>{const j=jobInfo(t,D);return <tr key={t.id}><td>{fd(t.date)}</td><td>{nameOf(t.employeeId)}</td><td>{j.label}{j.wo&&j.project&&<small>Project: {j.project.name}</small>}</td>
      <td>{t.end?eh(t).toFixed(2):<>Clocked in {new Date(t.start).toLocaleTimeString([],{hour:'numeric',minute:'2-digit'})} <button className="text" onClick={()=>clockOut(t)}>Clock out</button></>}</td>{isOwner&&<td>{money(eh(t)*entryRate(t,employees))}</td>}
      <td><button className="text danger" onClick={()=>{if(hpfConfirm('Delete this time entry?'))update({timeEntries:entries.filter(x=>x.id!==t.id)})}}>Delete</button></td></tr>})}</tbody></table>{!entries.length&&<div className="empty">No time recorded yet.</div>}</section></main>;
}
function Mileage({mileage,update,company,period,ask,clearAsk}){
  const[d,setD]=useState(null);useEffect(()=>{if(ask&&ask.type==='trip'){setD({id:uid(),date:today(),from:'',to:'',purpose:'',miles:''});clearAsk()}},[ask]);const rows=mileage.filter(x=>x.date.startsWith(period)).sort((a,b)=>a.date<b.date?1:-1),miles=rows.reduce((a,x)=>a+(+x.miles||0),0),rate=+company.mileageRate||0;
  const f=k=>e=>setD({...d,[k]:e.target.value});
  return <><div className="bar"><h2>Mileage log</h2><div className="actions"><label className="caption" style={{margin:0}}>Rate $/mi <Cell type="number" step=".01" style={{width:80}} value={company.mileageRate} onCommit={v=>update({company:{...company,mileageRate:v}})}/></label></div></div>
    {d&&<section className="expense"><div className="form4"><Field label="Date"><input type="date" value={d.date} onChange={f('date')}/></Field><Field label="From"><input value={d.from} onChange={f('from')}/></Field><Field label="To"><input value={d.to} onChange={f('to')}/></Field><Field label="Miles"><input type="number" step=".1" value={d.miles} onChange={f('miles')}/></Field></div><Field label="Purpose / job"><input value={d.purpose} onChange={f('purpose')}/></Field><div className="actions"><button onClick={()=>setD(null)}>Cancel</button><button className="orange" onClick={()=>{if(+d.miles>0){update({mileage:mileage.some(x=>x.id===d.id)?mileage.map(x=>x.id===d.id?d:x):[d,...mileage]});setD(null)}}}>Save trip</button></div></section>}
    <section className="metrics"><Metric value={`${miles.toLocaleString()} mi`} label="Miles this month"/><Metric value={money(miles*rate)} label="Mileage deduction this month"/></section>
    <section className="panel"><table><thead><tr><th>Date</th><th>From</th><th>To</th><th>Purpose</th><th>Miles</th><th></th></tr></thead><tbody>{rows.map(x=><tr key={x.id}><td>{fd(x.date)}</td><td>{x.from}</td><td>{x.to}</td><td>{x.purpose}</td><td>{x.miles}</td><td><button className="text" onClick={()=>setD(x)}>Edit</button><button className="text danger" onClick={()=>{if(hpfConfirm('Delete this trip?'))update({mileage:mileage.filter(m=>m.id!==x.id)})}}>Delete</button></td></tr>)}</tbody></table>{!rows.length&&<div className="empty">No trips logged this month.</div>}</section></>;
}
const JAC=new WeakMap();
function jobAgg(D){const c=JAC.get(D.expenses),mb=Math.floor(Date.now()/60000);
  if(c&&c.docs===D.docs&&c.te===D.timeEntries&&c.wo===D.workOrders&&c.po===D.purchaseOrders&&c.rates===RATES&&c.mb===mb)return c;
  const expDirect=new Map(),labDirect=new Map(),poolE=new Map(),poolL=new Map(),invs=new Map(),tot=new Map(),add=(m,k,v)=>m.set(k,(m.get(k)||0)+v);
  D.docs.forEach(d=>{if(d.type==='Invoice'&&d.projectId){const a=invs.get(d.projectId);a?a.push(d):invs.set(d.projectId,[d]);add(tot,d.projectId,sum(d).sub)}});
  D.expenses.forEach(e=>{const a=+e.amount||0;if(e.invoiceId)add(expDirect,e.invoiceId,a);else{const k=expProject(e,D.docs,D.purchaseOrders);if(k)add(poolE,k,a)}});
  D.timeEntries.forEach(t=>{const h=+eh(t)||0;if(h<=0)return;const cost=h*entryRate(t),di=directInv(t,D);if(di)add(labDirect,di.id,cost);else{const k=timeProject(t,D);if(k)add(poolL,k,cost)}});
  const r={docs:D.docs,te:D.timeEntries,wo:D.workOrders,po:D.purchaseOrders,rates:RATES,mb,expDirect,labDirect,poolE,poolL,invs,tot};JAC.set(D.expenses,r);return r}
function jobCost(d,D){
  // `d` can be the invoice as it's being edited (unsaved), not just the saved copy in
  // D.docs. A.tot was built from D.docs, so if this invoice is already saved, that
  // total still carries ITS OLD (saved) subtotal, not whatever the user has typed so
  // far. Swap that stale contribution out for the live `billed` before sharing out the
  // project's pooled (not-assigned-to-one-invoice) expenses/labor, so editing an
  // invoice's amounts updates its share of those pooled costs immediately instead of
  // only after Save.
  const A=jobAgg(D),billed=sum(d).sub,pr=pidx(D.projects).get(d.projectId);let exp=A.expDirect.get(d.id)||0,lab=A.labDirect.get(d.id)||0;
  if(pr){const mine=A.invs.get(pr.id)||[],saved=mine.find(x=>x.id===d.id),tot=(A.tot.get(pr.id)||0)-(saved?sum(saved).sub:0)+billed,n=mine.length+(saved?0:1),share=tot>0?billed/tot:1/n;
    exp+=share*(A.poolE.get(pr.id)||0);lab+=share*(A.poolL.get(pr.id)||0)}
  return{billed,exp,lab,profit:billed-exp-lab,pr,direct:t=>directInv(t,D)};
}
function JobProfit({docs,expenses,workOrders,entries,year,employees,projects,purchaseOrders}){
  const[cap,setCap]=useState(150);
  const D={docs,expenses,workOrders,projects,employees,purchaseOrders,timeEntries:entries};
  const rows=docs.filter(d=>d.type==='Invoice'&&d.date.startsWith(year)).map(d=>({d,...jobCost(d,D)})).sort((a,b)=>b.profit-a.profit);
  const inv=docs.filter(d=>d.type==='Invoice'),T=k=>rows.reduce((a,r)=>a+r[k],0),worked=entries.filter(t=>eh(t)>0);
  const unrated=worked.filter(t=>entryRate(t,employees)===0).length,orphans=worked.filter(t=>!directInv(t,D)&&!timeProject(t,D));
  const pj=projects.map(pr=>{const F=pf(pr,D),billed=F.invs.reduce((a,d)=>a+sum(d).sub,0),exp=F.outs.filter(x=>x.cat!=='Labor').reduce((a,x)=>a+x.amount,0);return{pr,billed,exp,lab:F.laborCost,hours:F.laborHours,profit:billed-exp-F.laborCost}}).filter(r=>r.billed||r.exp||r.lab);
  const byWo=new Map();worked.forEach(t=>{if(t.woId){const a=byWo.get(t.woId);if(a)a.push(t);else byWo.set(t.woId,[t])}});const woBilled=new Set(inv.map(d=>d.woId).filter(Boolean)),invNums=new Set(inv.map(d=>d.number));
  const wr=workOrders.map(w=>{const es=byWo.get(w.id)||[],billed=woBilled.has(w.id)||!!(w.invoiceNumber&&invNums.has(w.invoiceNumber));return{w,hours:es.reduce((a,t)=>a+eh(t),0),lab:es.reduce((a,t)=>a+eh(t)*entryRate(t,employees),0),billed}}).filter(r=>r.hours>0&&!r.billed);
  return <><p className="caption">Jobs invoiced in {year}. Billed = invoice subtotal (before tax). Expenses and labor assigned to an invoice (or to a work order billed on it) count in full. Costs charged to a project but not to a specific invoice are shared across that project's invoices by invoice size. Labor is hours at each employee's labor rate.</p>
    {unrated>0&&<p className="notice">{unrated} time {unrated===1?'entry has':'entries have'} no labor rate, so {unrated===1?'it counts':'they count'} as $0. Set the employee's labor cost rate on the Employee page, or enter a rate when adding time.</p>}
    {orphans.length>0&&<p className="notice">{orphans.length} time {orphans.length===1?'entry':'entries'} ({orphans.reduce((a,t)=>a+eh(t),0).toFixed(2)} h) {orphans.length===1?'isn’t':'aren’t'} tied to any job yet, so {orphans.length===1?'its':'their'} labor isn’t counted here. On the work order, choose a Project or the invoice it was billed on.</p>}
    <section className="panel"><table><thead><tr><th>Invoice</th><th>Customer</th><th>Project</th><th>Billed</th><th>Expenses</th><th>Labor</th><th>Profit</th><th>Margin</th></tr></thead><tbody>
      {rows.slice(0,cap).map(r=><tr key={r.d.id} className={r.profit<0?'owed':''}><td>#{r.d.number}</td><td>{r.d.customer.name||'—'}</td><td>{r.pr?.name||'—'}</td><td>{money(r.billed)}</td><td>{money(r.exp)}</td><td>{money(r.lab)}</td><td><b>{money(r.profit)}</b></td><td>{r.billed?Math.round(r.profit/r.billed*100)+'%':'—'}</td></tr>)}
      {rows.length>0&&<tr><td colSpan="3"><b>Total</b></td><td><b>{money(T('billed'))}</b></td><td><b>{money(T('exp'))}</b></td><td><b>{money(T('lab'))}</b></td><td><b>{money(T('profit'))}</b></td><td>{T('billed')?Math.round(T('profit')/T('billed')*100)+'%':'—'}</td></tr>}</tbody></table>{rows.length>cap&&<div className="adds"><button onClick={()=>setCap(1e9)}>Show all {rows.length} invoices</button><span className="caption" style={{margin:0}}>Showing the {cap} most profitable. Totals include every invoice.</span></div>}{!rows.length&&<div className="empty">No invoices this year.</div>}</section>
    {pj.length>0&&<section className="panel chartCard"><h2>By project (all invoices, expenses and labor)</h2><table><thead><tr><th>Project</th><th>Billed</th><th>Expenses</th><th>Labor</th><th>Hours</th><th>Profit</th></tr></thead><tbody>{pj.map(r=><tr key={r.pr.id} className={r.profit<0?'owed':''}><td><b>{r.pr.name}</b><small>{r.pr.client.name}</small></td><td>{money(r.billed)}</td><td>{money(r.exp)}</td><td>{money(r.lab)}</td><td>{r.hours.toFixed(2)}</td><td><b>{money(r.profit)}</b></td></tr>)}</tbody></table></section>}
    {wr.length>0&&<section className="panel chartCard"><h2>Work orders not billed yet</h2><table><thead><tr><th>Work order</th><th>Customer</th><th>Hours</th><th>Labor so far</th></tr></thead><tbody>{wr.map(r=><tr key={r.w.id}><td>#{r.w.number}</td><td>{r.w.customer.name||'—'}</td><td>{r.hours.toFixed(2)}</td><td>{money(r.lab)}</td></tr>)}</tbody></table><p className="caption">Create an invoice from the work order (or pick the work order on an invoice) and this labor moves into that invoice's job costs.</p></section>}</>;
}
const FinCtx=React.createContext(null);
function WOPickInv({value,onChange}){const x=useContext(FinCtx),wos=x?.data.workOrders||[];if(!wos.length)return null;return <Field label="Work order (for job costing)"><select value={value||''} onChange={e=>onChange(e.target.value)}><option value="">None</option>{wos.map(w=><option key={w.id} value={w.id}>#{w.number} {w.customer.name}</option>)}</select></Field>}
function JobCosts({doc}){const x=useContext(FinCtx);if(!x||!x.isOwner||doc.type!=='Invoice')return null;const c=jobCost(doc,{...x.data,timeEntries:x.data.timeEntries});return <p className="notice">Job costs · Billed <b>{money(c.billed)}</b> · Expenses <b>{money(c.exp)}</b> · Labor <b>{money(c.lab)}</b> · Profit <b className={c.profit<0?'balance':''}>{money(c.profit)}</b></p>}
function TimePanel({data,update,woId,projectId,isOwner,exists=true}){
  const{employees,timeEntries:all}=data,[f,setF]=useState({emp:'',date:today(),hours:'',note:''});
  const emp=employees.find(e=>e.id===f.emp)||employees[0];
  const list=all.filter(t=>woId?t.woId===woId:timeProject(t,data)===projectId).sort((a,b)=>a.date<b.date?1:-1);
  const hrs=list.reduce((a,t)=>a+(+eh(t)||0),0),cost=list.reduce((a,t)=>a+(+eh(t)||0)*entryRate(t,employees),0);
  const add=()=>{
    if(!emp||!(+f.hours>0)){hpfAlert('Pick an employee and enter the hours worked.');return}
    update({timeEntries:[{id:uid(),employeeId:emp.id,woId:woId||'',projectId:woId?'':(projectId||''),start:f.date+'T08:00:00',end:f.date+'T08:00:00',date:f.date,hours:+f.hours,rate:0,at:Date.now(),note:f.note},...all]});
    setF({...f,hours:'',note:''})};
  return <section className="card chartCard"><h2>Employee time</h2>{isOwner&&<p className="caption">Job labor is charged at {money(LAB.r1)}/hr for the first person on the job and {money(LAB.r2)}/hr for each additional person (change these in Settings › General).</p>}
    {!exists?<p className="caption">Save this first, then you can add employee time to it.</p>:!employees.length?<p className="notice">No employees yet. An owner can add them with + Employee in the left column.</p>:<>
      <div className="form4"><Field label="Employee"><select value={emp?.id||''} onChange={e=>setF({...f,emp:e.target.value})}>{employees.map(e=><option key={e.id} value={e.id}>{e.name}</option>)}</select></Field><Field label="Date worked"><input type="date" value={f.date} onChange={e=>setF({...f,date:e.target.value})}/></Field><Field label="Hours"><input type="number" step=".25" value={f.hours} onChange={e=>setF({...f,hours:e.target.value})}/></Field></div>
      <div style={{display:'flex',gap:10,margin:'4px 0 10px'}}><input style={{flex:1}} placeholder="Note (optional)" value={f.note} onChange={e=>setF({...f,note:e.target.value})}/><button className="orange" onClick={add}>Add time</button></div></>}
    {list.length>0&&<table><thead><tr><th>Date</th><th>Employee</th>{!woId&&<th>Charged to</th>}<th>Note</th><th>Hours</th>{isOwner&&<><th>Rate</th><th>Labor cost</th></>}<th></th></tr></thead><tbody>
      {list.map(t=><tr key={t.id}><td>{fd(t.date)}</td><td>{employees.find(e=>e.id===t.employeeId)?.name||'Removed employee'}</td>{!woId&&<td>{jobInfo(t,data).label}</td>}<td>{t.note||'—'}</td><td>{(+eh(t)||0).toFixed(2)}</td>{isOwner&&<><td>{money(entryRate(t,employees))}</td><td>{money((+eh(t)||0)*entryRate(t,employees))}</td></>}<td><button className="text danger" onClick={()=>{if(hpfConfirm('Delete this time entry?'))update({timeEntries:all.filter(x=>x.id!==t.id)})}}>Delete</button></td></tr>)}
      <tr><td colSpan={woId?3:4}><b>Total</b></td><td><b>{hrs.toFixed(2)} h</b></td>{isOwner&&<><td></td><td><b>{money(cost)}</b></td></>}<td></td></tr></tbody></table>}
    {exists&&!list.length&&<div className="empty">No time recorded yet.</div>}</section>;
}
function Employees({employees,payroll,entries,update,trashIt,log,seed,clearSeed,ctx}){
  const[q,setQ]=useState(''),[draft,setDraft]=useState(null),[viewId,setViewId]=useState(null),year=today().slice(0,4);
  useEffect(()=>{if(seed){setDraft(seed);setViewId(null);clearSeed()}},[seed]);
  const f=k=>e=>setDraft({...draft,[k]:e.target.value});
  const saveEmp=()=>{const e=draft;if(!e.name.trim())return;const ex=employees.some(x=>x.id===e.id);update({employees:ex?employees.map(x=>x.id===e.id?e:x):[...employees,e],...log(`${ex?'Updated':'Added'} employee ${e.name}`)});setDraft(null)};
  const remove=e=>{if(hpfConfirm(`Remove ${e.name}? Past pay records and time entries stay.`)){update({employees:employees.filter(x=>x.id!==e.id),...trashIt('employee',e,`Employee ${e.name}`),...log(`Removed employee ${e.name}`)});setViewId(null)}};
  const cancelDraft=useGuard(draft,()=>draft&&saveEmp(),()=>setDraft(null));
  const doImport=recs=>{const seen=new Set(employees.map(e=>e.name.trim().toLowerCase())),add=[];let skip=0;
    recs.forEach(r=>{const nm=(r.name||'').trim();if(!nm||seen.has(nm.toLowerCase())){skip++;return}seen.add(nm.toLowerCase());const rt=String(r.rate||'').replace(/[^0-9.]/g,'');add.push({...blankEmp(),name:nm,phone:r.phone||'',email:r.email||'',address:r.address||'',position:r.position||'',hired:csvDate(r.hired)||today(),type:/sal/i.test(r.type||'')?'Salary':'Hourly',rate:rt,emName:r.emName||'',emPhone:r.emPhone||'',notes:r.notes||''})});
    if(!add.length)return hpfAlert(`Nothing to import. ${skip} row(s) had no name or already exist.`);
    if(hpfConfirm(`Import ${add.length} new employee(s)?${skip?` ${skip} row(s) skipped (no name, or already in your list).`:''}`))update({employees:[...employees,...add],...log(`Imported ${add.length} employees from CSV`)})};
  const rate=e=>`${money(e.rate)}${e.type==='Hourly'?' / hr':' / pay period'}`;
  const v=employees.find(e=>e.id===viewId);
  if(draft)return <main><div className="bar"><h1>{employees.some(x=>x.id===draft.id)?'Edit employee':'New employee'}</h1><div className="actions"><button onClick={cancelDraft}>Cancel (Esc)</button><button className="orange" onClick={saveEmp}>Save employee (Ctrl+S)</button></div></div>
    <div className="grid"><section className="card"><h2>Contact information</h2><Field label="Employee name"><input value={draft.name} onChange={f('name')} autoFocus/></Field><Field label="Contact phone"><input value={draft.phone} onChange={f('phone')}/></Field><Field label="Contact email"><input value={draft.email} onChange={f('email')}/></Field><Field label="Home address"><textarea value={draft.address} onChange={f('address')}/></Field></section>
    <section className="card"><h2>Employment info</h2><div className="twos"><Field label="Position"><input value={draft.position} onChange={f('position')}/></Field><Field label="Hire date"><input type="date" value={draft.hired} onChange={f('hired')}/></Field></div><div className="twos"><Field label="Pay type"><select value={draft.type} onChange={f('type')}><option>Hourly</option><option>Salary</option></select></Field><Field label={draft.type==='Hourly'?'Hourly rate':'Pay per pay period'}><input type="number" step=".01" value={draft.rate} onChange={f('rate')}/></Field></div>
      <div className="twos"><Field label="Emergency contact name"><input value={draft.emName} onChange={f('emName')}/></Field><Field label="Emergency contact phone"><input value={draft.emPhone} onChange={f('emPhone')}/></Field></div><Field label="Notes"><textarea value={draft.notes} onChange={f('notes')}/></Field></section></div></main>;
  if(v){const hrs=entries.filter(t=>t.employeeId===v.id&&(t.date||'').startsWith(year)).reduce((a,t)=>a+(eh(t)||0),0),recs=payroll.filter(p=>p.employeeId===v.id).sort((a,b)=>a.date<b.date?1:-1),gross=recs.filter(p=>p.date.startsWith(year)).reduce((a,p)=>a+(+p.gross||0),0);
    return <main><div className="bar"><div><p>EMPLOYEE</p><h1>{v.name}</h1></div><div className="actions"><button onClick={()=>setViewId(null)}>← All employees</button><button onClick={()=>setDraft(v)}>Edit</button></div></div>
    <section className="metrics"><Metric value={rate(v)} label={`${v.position||'Employee'} · ${v.type}`}/><Metric value={`${hrs.toFixed(2)} h`} label={`Hours clocked in ${year}`}/><Metric value={money(gross)} label={`Gross pay in ${year}`}/></section>
    <div className="grid"><section className="card"><h2>Contact information</h2><KV rows={[['Contact phone',v.phone],['Contact email',v.email],['Home address',v.address]]}/></section>
    <section className="card"><h2>Employment info</h2><KV rows={[['Position',v.position],['Hire date',v.hired?fd(v.hired):''],['Emergency contact name',v.emName],['Emergency contact phone',v.emPhone],['Notes',v.notes]]}/></section></div>
    <section className="panel chartCard"><h2>Pay records</h2><table><thead><tr><th>Date</th><th>Hours</th><th>Gross</th><th>Withheld</th><th>Net</th></tr></thead><tbody>{recs.slice(0,12).map(p=><tr key={p.id}><td>{fd(p.date)}</td><td>{p.hours||'—'}</td><td>{money(p.gross)}</td><td>{money(p.withheld)}</td><td>{money(p.net)}</td></tr>)}</tbody></table>{!recs.length&&<div className="empty">No pay recorded yet. Record pay under Financial Tracking › Payroll.</div>}</section>
    {(()=>{const by={};entries.filter(t=>t.employeeId===v.id&&eh(t)>0&&(t.date||'').startsWith(year)).forEach(t=>{const j=jobInfo(t,ctx),r=by[j.label]=by[j.label]||{label:j.label,project:j.project?.name||'—',hours:0,cost:0};r.hours+=eh(t);r.cost+=eh(t)*entryRate(t,employees)});const rs=Object.values(by).sort((a,b)=>b.hours-a.hours);
      return <section className="panel chartCard"><h2>Hours by work order / project · {year}</h2><table><thead><tr><th>Job</th><th>Project</th><th>Hours</th><th>Labor cost</th></tr></thead><tbody>{rs.map(r=><tr key={r.label}><td><b>{r.label}</b></td><td>{r.project}</td><td>{r.hours.toFixed(2)}</td><td>{money(r.cost)}</td></tr>)}</tbody></table>{!rs.length&&<div className="empty">No hours clocked this year. Clock in under Time Clock and pick a work order or project.</div>}</section>})()}</main>}
  const rows=employees.filter(e=>(e.name+e.phone+e.email+(e.position||'')).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.name.localeCompare(b.name));
  return <main><div className="bar"><h1>Employees</h1><div className="actions"><input placeholder="Search name, phone, email, position" value={q} onChange={e=>setQ(e.target.value)}/><CsvImport fields={EMP_FIELDS} fname="employees-template.csv" template={`Name,Contact phone,Contact email,Home address,Position,Hire date,Pay type,Rate,Emergency contact name,Emergency contact phone,Notes\n${csvQ('Pat Doe')},${csvQ('631-555-0111')},${csvQ('pat@example.com')},${csvQ('5 Oak St, Ronkonkoma, NY')},Installer,10/04/2026,Hourly,35,${csvQ('Sam Doe')},${csvQ('631-555-0122')},\n`} onRecords={doImport}/></div></div>
    <section className="panel"><table><thead><tr><th>Employee</th><th>Contact phone · email</th><th>Position</th><th>Pay</th><th>Hired</th><th></th></tr></thead><tbody>
      {rows.map(e=><tr key={e.id}><td><b>{e.name}</b></td><td>{e.phone?`Phone: ${e.phone}`:'—'}<small>{e.email?`Email: ${e.email}`:''}</small></td><td>{e.position||'—'}</td><td>{e.rate!==''&&e.rate!=null?rate(e):'—'}</td><td>{fd(e.hired)||'—'}</td><td><button className="text" onClick={()=>setViewId(e.id)}>View</button><button className="text" onClick={()=>setDraft(e)}>Edit</button><button className="text danger" onClick={()=>remove(e)}>Delete</button></td></tr>)}
    </tbody></table>{!rows.length&&<div className="empty">No employees yet. Use + Employee in the left column.</div>}</section></main>;
}
function ClientReceivables({docs}){
  const inv=docs.filter(d=>d.type==='Invoice'),by={};
  inv.filter(d=>sum(d).balance>0).forEach(d=>{const k=(d.customer.name||'(No client)').trim(),r=by[k]=by[k]||{name:k,n:0,bal:0,worst:0};r.n++;r.bal+=sum(d).balance;r.worst=Math.max(r.worst,daysOver(d))});
  const rows=Object.values(by).sort((a,b)=>b.bal-a.bal);
  return <><section className="panel"><h2>Receivables by client</h2><table><thead><tr><th>Client</th><th>Open invoices</th><th>Balance due</th><th>Oldest overdue</th></tr></thead><tbody>
    {rows.map(r=><tr key={r.name} className={r.worst>0?'owed':''}><td><b>{r.name}</b></td><td>{r.n}</td><td><b className="balance">{money(r.bal)}</b></td><td>{r.worst>0?`${r.worst} days`:'Not overdue'}</td></tr>)}
    {rows.length>1&&<tr><td><b>Total</b></td><td>{rows.reduce((a,r)=>a+r.n,0)}</td><td><b>{money(rows.reduce((a,r)=>a+r.bal,0))}</b></td><td></td></tr>}</tbody></table>{!rows.length&&<div className="empty">Nobody owes you anything right now.</div>}</section>
    <div className="chartCard"><Receivables inv={inv}/></div></>;
}
const Proj=React.createContext([]);
const seq=(list,pre)=>{const p=pre+prefix();let h=0;list.forEach(w=>{if(String(w.number||'').startsWith(p))h=Math.max(h,Number(String(w.number).slice(p.length))||0)});return p+String(h+1).padStart(3,'0')};
const SHEET_CATS=['Labor','Materials','Subcontractors','Equipment','Permits','Other'],PO_CATS=SHEET_CATS.filter(c=>c!=='Labor');
const CAT2EXP={Materials:'Materials',Subcontractors:'Subcontractors',Equipment:'Tools & Equipment',Permits:'Permits',Other:'Other'};
const sheetCat=c=>({Materials:'Materials',Subcontractors:'Subcontractors','Tools & Equipment':'Equipment',Permits:'Permits'}[c]||'Other');
const PO_STATUS=['Draft','Sent','Acknowledged','Partially Received','Received','Closed','Cancelled'],RFQ_STATUS=['Draft','Sent','Quotes Received','Awarded','Closed','Cancelled'],RFI_STATUS=['Open','Answered','Closed','Void'],PROJ_STATUS=['Planning','Bidding','Active','On Hold','Completed','Cancelled'];
const nid=()=>crypto.randomUUID();
const blankProject=l=>({id:nid(),number:seq(l,'PRJ:'),name:'',client:{name:'',address:'',phone:'',email:''},address:'',status:'Planning',start:today(),end:'',notes:'',sheet:{lines:[],contingency:5,markup:20}});
const blankPO=l=>({id:nid(),number:seq(l,'PO:'),date:today(),projectId:'',vendor:{name:'',contact:'',phone:'',email:'',address:''},delivery:'',status:'Draft',items:[{id:nid(),partId:'',category:'Materials',description:'',qty:1,unitCost:'',received:0}],shipping:'',notes:''});
const blankRFQ=l=>({id:nid(),number:seq(l,'RFQ:'),date:today(),projectId:'',subject:'',scope:'',due:'',status:'Draft',items:[{id:nid(),description:'',qty:1,unit:'ea'}],vendors:[],awarded:''});
const blankRFI=l=>({id:nid(),number:seq(l,'RFI:'),date:today(),projectId:'',subject:'',to:{name:'',company:'',email:''},question:'',priority:'Normal',due:'',status:'Open',response:'',responseDate:'',costImpact:'',scheduleImpact:''});
const rateOf2=e=>e?(+e.costRate>0?+e.costRate:(e.type==='Hourly'?+e.rate||0:0)):0;
const eh=t=>t.end?(+t.hours||0):Math.max(0,(Date.now()-new Date(t.start))/36e5);
let RATES={},LAB={r1:85,r2:50};
const entryRate=t=>RATES[t.id]!=null?RATES[t.id]:LAB.r2;
function buildRates(entries,D,co){
  const r1=+co.laborRate1>0?+co.laborRate1:85,r2=co.laborRate2===''||co.laborRate2==null||isNaN(+co.laborRate2)?50:+co.laborRate2;LAB={r1,r2};
  const idx=new Map(entries.map((t,i)=>[t.id,i])),out={},groups={};
  [...entries].sort((a,b)=>(a.date||'')<(b.date||'')?-1:(a.date||'')>(b.date||'')?1:((a.at||0)-(b.at||0))||(idx.get(b.id)-idx.get(a.id))).forEach(t=>{
    const key=timeProject(t,D)||t.woId||'',g=groups[key]=groups[key]||new Map();if(!g.has(t.employeeId))g.set(t.employeeId,g.size);out[t.id]=g.get(t.employeeId)===0?r1:r2});
  RATES=out;
}
const poTotal=o=>o.items.reduce((a,x)=>a+(+x.qty||0)*(+x.unitCost||0),0)+(+o.shipping||0);
const sheetTotals=sh=>{const direct=sh.lines.reduce((a,l)=>a+(+l.qty||0)*(+l.cost||0),0),cont=direct*(+sh.contingency||0)/100,cost=direct+cont,markup=cost*(+sh.markup||0)/100;return{direct,cont,cost,markup,price:cost+markup}};
const LKC=new WeakMap(),PRC=new WeakMap();
function look(D){let c=LKC.get(D.docs);if(!c||c.wos!==D.workOrders){c={wos:D.workOrders,woById:new Map(D.workOrders.map(w=>[w.id,w])),invByNum:new Map(),estByNum:new Map(),invByWo:new Map()};
  D.docs.forEach(d=>{if(d.type==='Invoice'){if(!c.invByNum.has(d.number))c.invByNum.set(d.number,d);if(d.woId&&!c.invByWo.has(d.woId))c.invByWo.set(d.woId,d)}else if(d.type==='Estimate'&&!c.estByNum.has(d.number))c.estByNum.set(d.number,d)});LKC.set(D.docs,c)}return c}
const pidx=list=>{let m=PRC.get(list);if(!m){m=new Map(list.map(x=>[x.id,x]));PRC.set(list,m)}return m};
const woProject=(w,D)=>{if(!w)return'';const L=look(D);return w.projectId||(L.invByNum.get(w.invoiceNumber)||{}).projectId||(L.estByNum.get(w.estimateNumber)||{}).projectId||''};
const timeProject=(t,D)=>t.projectId||woProject(look(D).woById.get(t.woId),D);
const directInv=(t,D)=>{if(!t.woId)return null;const L=look(D),w=L.woById.get(t.woId);return L.invByWo.get(t.woId)||(w&&w.invoiceNumber?L.invByNum.get(w.invoiceNumber):null)||null};
const jobInfo=(t,D)=>{const w=look(D).woById.get(t.woId),pr=pidx(D.projects).get(timeProject(t,D));return{wo:w,project:pr,label:w?`WO #${w.number}${w.customer.name?` · ${w.customer.name}`:''}`:pr?`Project: ${pr.name}`:'No job'}};
const expProject=(e,docs,pos)=>e.projectId||(e.invoiceId&&(pidx(docs).get(e.invoiceId)||{}).projectId)||(e.poId&&(pidx(pos).get(e.poId)||{}).projectId)||'';
let RK=null;const ensureRates=(entries,D,co)=>{const k=[entries,D.docs,D.workOrders,co.laborRate1,co.laborRate2];if(RK&&RK.every((v,i)=>v===k[i]))return;RK=k;buildRates(entries,D,co)};
const PIX=new WeakMap();
function projIndex(D){const c=PIX.get(D.expenses);if(c&&c.docs===D.docs&&c.pos===D.purchaseOrders&&c.te===D.timeEntries&&c.wo===D.workOrders)return c;
  const add=(m,k,v)=>{const a=m.get(k);if(a)a.push(v);else m.set(k,[v])},invs=new Map(),exps=new Map(),labor=new Map(),poL=new Map();
  D.docs.forEach(d=>{if(d.type==='Invoice'&&d.projectId)add(invs,d.projectId,d)});
  D.expenses.forEach(e=>{const k=expProject(e,D.docs,D.purchaseOrders);if(k)add(exps,k,e)});
  D.timeEntries.forEach(t=>{const k=timeProject(t,D);if(k)add(labor,k,t)});
  D.purchaseOrders.forEach(o=>{if(o.projectId&&o.status!=='Cancelled')add(poL,o.projectId,o)});
  const r={docs:D.docs,pos:D.purchaseOrders,te:D.timeEntries,wo:D.workOrders,invs,exps,labor,poL};PIX.set(D.expenses,r);return r}
function pf(p,D){
  const{employees}=D,ix=projIndex(D),emp=pidx(employees);
  const invs=ix.invs.get(p.id)||[];
  const ins=invs.flatMap(d=>{const t=sum(d),f=t.total>0?t.tax/t.total:0;return(d.payments||[]).map(q=>({date:q.date||d.date,desc:`Payment · Invoice #${d.number}`,ref:`Invoice #${d.number}`,party:d.customer.name,amount:+q.amount||0,tax:(+q.amount||0)*f,method:q.method||''}))});
  const labor=(ix.labor.get(p.id)||[]).filter(t=>eh(t)>0).map(t=>{const r=entryRate(t,employees),e=emp.get(t.employeeId);return{id:t.id,date:t.date,desc:`Labor · ${e?e.name:'Employee'} · ${(+eh(t)).toFixed(2)} h`,party:'Time clock',amount:(+eh(t)||0)*r,cat:'Labor',hours:+eh(t),unrated:r===0,poId:'',method:''}});
  const outs=[...(ix.exps.get(p.id)||[]).map(e=>({id:e.id,date:e.date,desc:e.description||e.category,party:e.vendor||'',amount:+e.amount||0,cat:sheetCat(e.category),poId:e.poId||'',method:e.method||''})),...labor].sort((a,b)=>a.date<b.date?-1:1);
  const pos=(ix.poL.get(p.id)||[]).map(o=>({o,total:poTotal(o),paid:outs.filter(x=>x.poId===o.id).reduce((a,x)=>a+x.amount,0)}));
  return{invs,ins,outs,pos,labor,laborCost:labor.reduce((a,x)=>a+x.amount,0),laborHours:labor.reduce((a,x)=>a+x.hours,0),unrated:labor.filter(x=>x.unrated).length,committed:pos.reduce((a,x)=>a+Math.max(0,x.total-x.paid),0),billed:invs.reduce((a,d)=>a+sum(d).total,0),received:ins.reduce((a,x)=>a+x.amount,0),spent:outs.reduce((a,x)=>a+x.amount,0)};
}
function cashFlow(F){
  const ev=[...F.ins.map(x=>({d:x.date,i:x.amount,o:0})),...F.outs.map(x=>({d:x.date,i:0,o:x.amount}))].filter(e=>e.d);
  if(!ev.length)return[];
  const first=ev.reduce((a,e)=>e.d<a?e.d:a,ev[0].d).slice(0,7),last=[today().slice(0,7),...ev.map(e=>e.d.slice(0,7))].sort().pop(),out=[];
  let[y,m]=first.split('-').map(Number),ci=0,co=0,g=0;
  while(g++<60){const k=`${y}-${String(m).padStart(2,'0')}`;ev.filter(e=>e.d.startsWith(k)).forEach(e=>{ci+=e.i;co+=e.o});out.push({label:`${MON[m-1]} '${String(y).slice(2)}`,v:[ci,co,ci-co]});if(k>=last)break;m++;if(m>12){m=1;y++}}
  return out;
}
function ProjectPick({value,onChange}){const ps=useContext(Proj);return <Field label="Project"><select value={value||''} onChange={e=>onChange(e.target.value)}><option value="">No project</option>{ps.map(p=><option key={p.id} value={p.id}>{p.name||p.number}</option>)}</select></Field>}
function usePM(data,update,log,trashIt,key,kind,label){
  const list=data[key],[d,setD]=useState(null),[prev,setPrev]=useState(null);
  const save=r=>{const ex=list.some(x=>x.id===r.id);update({[key]:ex?list.map(x=>x.id===r.id?r:x):[r,...list],...(key==='purchaseOrders'&&r.vendor?{suppliers:addVendor(r.vendor,data.suppliers)}:{}),...log(`Saved ${label} #${r.number}`)});setD(null)};
  const remove=r=>{if(hpfConfirm(`Delete ${label} #${r.number}?`))update({[key]:list.filter(x=>x.id!==r.id),...trashIt(kind,r,`${label} #${r.number}`),...log(`Deleted ${label} #${r.number}`)})};
  return{list,d,setD,prev,setPrev,save,remove};
}
const ShowAll=({n,cap,onAll})=>n>cap?<div className="adds"><button onClick={onAll}>Show all {n}</button><span className="caption" style={{margin:0}}>Showing the first {cap}.</span></div>:null;
const ExpandCtx=React.createContext(false);
function Fold({head,children,force}){const xa=useContext(ExpandCtx),[o,setO]=useState(false),open=!!(force||xa||o);
  return <details className="fold" open={open||undefined} onToggle={e=>{if(!force&&!xa)setO(e.currentTarget.open)}}><summary>{head}</summary>{open?children:null}</details>}
function FolderList({label,items,groupOf,head,row,empty,extra,forceOpen}){
  const by={};items.forEach(it=>{const g=groupOf(it)||'(No project)';(by[g]=by[g]||[]).push(it)});
  const groups=Object.entries(by).sort((a,b)=>a[0].localeCompare(b[0]));
  return <Fold force={forceOpen} head={<><b>{label}</b><span>{groups.length} folder{groups.length===1?'':'s'} · {items.length} {items.length===1?'item':'items'}{extra?` · ${extra}`:''}</span></>}>
    {groups.map(([g,list])=><Fold key={g} force={forceOpen} head={<><b>{g}</b><span>{list.length}</span></>}><table><thead><tr>{head.map(h=><th key={h}>{h}</th>)}<th></th></tr></thead><tbody>{list.map(row)}</tbody></table></Fold>)}
    {!items.length&&<div className="empty">{empty}</div>}</Fold>;
}
function PctField({label,hint,value,onChange}){return <label className="pctf"><span>{label}</span><div><input type="number" min="0" step="0.5" value={value} onChange={e=>onChange(e.target.value)}/><i>%</i></div><small>{hint}</small></label>}
const pmTabs=o=>[['projects','Projects'],['tasks','Tasks & Gantt'],['master','All Projects'],['files','Files'],['po','Purchase Orders'],['rfq','RFQs'],['rfi','RFIs'],...(o?[['sheet','Estimate Sheet'],['fin','Project Financials']]:[])];
function ProjectMgmt({data,update,isOwner,log,trashIt,newEstimateFor,toInvoice,seed,clearSeed,req,clearReq,act,clearAct}){
  const[tab,setTabRaw]=useState(NAV.restore?NAV.pm:'projects'),[pid,setPid]=useState(NAV.restore?NAV.pid:''),setTab=t=>{NAV.pm=t;setTabRaw(t)};
  useEffect(()=>{NAV.pid=pid},[pid]);
  useEffect(()=>{if(!act)return;const m={po:'po',rfq:'rfq',rfi:'rfi'};if(m[act.type])setTab(m[act.type])},[act]);
  useEffect(()=>{if(seed)setTab('projects')},[seed]);
  useEffect(()=>{if(req){setTab(req.tab||'projects');if(req.pid)setPid(req.pid);if(!req.open&&!req.openId)clearReq()}},[req]);
  const tabs=pmTabs(isOwner);
  const sh={data,update,log,trashIt,isOwner};
  return <main><div className="bar"><div><p>PROJECT MANAGEMENT</p><h1>{tabs.find(t=>t[0]===tab)[1]}</h1></div>
    {(tab==='sheet'||tab==='fin'||tab==='tasks'||tab==='files')&&<div className="actions"><select style={{width:280}} value={pid} onChange={e=>setPid(e.target.value)}><option value="">Choose a project…</option>{data.projects.map(p=><option key={p.id} value={p.id}>{p.name||p.number}</option>)}</select></div>}</div>
    <div className="tabs">{tabs.map(([k,l])=><button key={k} className={tab===k?'active':''} onClick={()=>setTab(k)}>{l}</button>)}</div>
    {tab==='projects'&&<ProjectsTab {...sh} toInvoice={toInvoice} seed={seed} clearSeed={clearSeed} req={req} clearReq={clearReq} pick={(id,t)=>{setPid(id);setTab(t)}}/>}
    {tab==='files'&&(pid?<ProjectFiles data={data} pid={pid} update={update} log={log}/>:<p className="notice">Choose a project above to see and upload its PDF and DWG files.</p>)}
    {tab==='tasks'&&<TasksTab data={data} update={update} log={log} pid={pid}/>}
    {tab==='master'&&<MasterGantt data={data}/>}
    {tab==='po'&&<POTab req={req} clearReq={clearReq} {...sh} setTab={setTab} act={act} clearAct={clearAct}/>}
    {tab==='rfq'&&<RFQTab req={req} clearReq={clearReq} {...sh} setTab={setTab} act={act} clearAct={clearAct}/>}
    {tab==='rfi'&&<RFITab req={req} clearReq={clearReq} {...sh} act={act} clearAct={clearAct}/>}
    {tab==='sheet'&&isOwner&&<SheetTab data={data} update={update} log={log} pid={pid} newEstimateFor={newEstimateFor}/>}
    {tab==='fin'&&isOwner&&<FinTab data={data} pid={pid} update={update}/>}</main>;
}
function ProjectsTab({data,update,log,trashIt,isOwner,pick,toInvoice,seed,clearSeed,req,clearReq}){
  const{projects}=data,[d,setD]=useState(null);
  useEffect(()=>{if(seed){setD(seed);clearSeed()}},[seed]);
  useEffect(()=>{if(req&&req.open){const p=projects.find(x=>x.id===req.open);if(p){setD(p);clearReq()}}},[req,projects]);
  const save=()=>{if(!d.name.trim())return;const before=projects.find(x=>x.id===d.id),ex=!!before;
    const moved=ex&&okDate(before.start)&&okDate(d.start)&&before.start!==d.start,offset=moved?(dnum(d.start)-dnum(before.start))*24:0;
    const shiftedTasks=moved?data.tasks.map(t=>t.projectId===d.id?shiftTask(t,offset):t):null;
    update({projects:ex?projects.map(x=>x.id===d.id?{...d,files:x.files||d.files||[]}:x):[d,...projects],clients:addClient(d.client,data.clients),...(shiftedTasks?{tasks:shiftedTasks}:{}),...log(`${ex?'Updated':'Created'} project ${d.name}`+(moved?` and shifted its schedule by ${Math.round(offset/24)} day${Math.abs(Math.round(offset/24))===1?'':'s'} to match`:''))});setD(null)};
  const remove=p=>{if(hpfConfirm(`Delete project ${p.name}? Linked invoices, expenses and purchase orders stay, but are no longer tied to a project.`))update({projects:projects.filter(x=>x.id!==p.id),...trashIt('project',p,`Project ${p.name}`),...log(`Deleted project ${p.name}`)})};
  const f=k=>e=>setD({...d,[k]:e.target.value}),c=k=>e=>setD({...d,client:{...d.client,[k]:e.target.value}});
  if(d)return <><div className="bar"><h2>{projects.some(x=>x.id===d.id)?'Edit project':'New project'} #{d.number}</h2><div className="actions"><button onClick={()=>setD(null)}>Cancel</button><button className="orange" onClick={save}>Save project</button>{projects.some(x=>x.id===d.id)&&<button onClick={()=>toInvoice(d)}>Create invoice</button>}</div></div>
    <section className="card"><h2>Client</h2><ClientPick clients={data.clients} onPick={cl=>setD({...d,client:asCust(cl)})}/><div className="twos"><Field label="Company name"><input value={d.client.company||''} onChange={c('company')}/></Field><Field label="Contact name"><input value={d.client.contact||''} onChange={c('contact')}/></Field></div><div className="twos"><Field label="Client name"><input value={d.client.name} onChange={c('name')}/></Field><Field label="Phone"><input value={d.client.phone} onChange={c('phone')}/></Field></div><div className="twos"><Field label="Email"><input value={d.client.email} onChange={c('email')}/></Field><Field label="Client address"><input value={d.client.address} onChange={c('address')}/></Field></div></section>
    <section className="card chartCard"><h2>Project</h2><div className="twos"><Field label="Project name"><input value={d.name} onChange={f('name')} autoFocus/></Field><Field label="Job site address"><input value={d.address} onChange={f('address')}/></Field></div><div className="form4"><Field label="Status"><select value={d.status} onChange={f('status')}>{PROJ_STATUS.map(x=><option key={x}>{x}</option>)}</select></Field><Field label="Start"><input type="date" value={d.start} onChange={f('start')}/></Field><Field label="Target finish"><input type="date" value={d.end} onChange={f('end')}/></Field><Field label="Contract value ($)"><input type="number" step=".01" value={d.contract||''} onChange={f('contract')}/></Field></div>{d.estimateNumber&&<p className="caption">Converted from Estimate #{d.estimateNumber}</p>}</section>
    <TimePanel data={data} update={update} projectId={d.id} isOwner={isOwner} exists={projects.some(x=>x.id===d.id)}/>
    <section hidden><Field label="Notes"><textarea value={d.notes} onChange={f('notes')}/></Field></section><ProjectFiles data={data} pid={projects.some(x=>x.id===d.id)?d.id:''} update={update} log={log}/></>;
  return <><div className="bar"><p className="caption">Link invoices, estimates, work orders, expenses, time-clock hours and purchase orders to a project to see its money in, money out and cash flow. Add a project with + Project in the left column.</p></div>
    <FolderList label="Projects" items={projects} groupOf={p=>p.client.name} empty="No projects yet. Use + Project in the left column." head={['Project','Status',...(isOwner?['Contract / estimate','Billed','Received','Spent','Profit to date']:[])]}
      row={p=>{const F=isOwner?pf(p,data):null;return <tr key={p.id} className="doc"><td><b>{p.name}</b><small>#{p.number}{p.address?` · ${p.address}`:''}</small></td><td>{p.status}</td>
        {isOwner&&<><td>{money(+p.contract>0?p.contract:sheetTotals(p.sheet||{lines:[]}).price)}</td><td>{money(F.billed)}</td><td>{money(F.received)}</td><td>{money(F.spent)}</td><td><b className={F.received-F.spent<0?'balance':''}>{money(F.received-F.spent)}</b></td></>}
        <td><button className="text" onClick={()=>setD(p)}>Open</button>{isOwner&&<><button className="text" onClick={()=>pick(p.id,'sheet')}>Estimate sheet</button><button className="text" onClick={()=>pick(p.id,'fin')}>Financials</button></>}<button className="text" onClick={()=>toInvoice(p)}>→ Invoice</button><button className="text danger" onClick={()=>remove(p)}>Delete</button></td></tr>}}/></>;
}
function POTab({data,update,log,trashIt,setTab,act,clearAct,req,clearReq}){
  const{list,d,setD,prev,setPrev,save,remove}=usePM(data,update,log,trashIt,'purchaseOrders','po','PO');
  useEffect(()=>{if(act&&act.type==='po'){const po=blankPO(list),sp=act.vendor&&data.suppliers.find(x=>x.id===act.vendor);if(sp){po.supplierId=sp.id;po.vendor={name:sp.name,contact:sp.contact||'',phone:sp.phone||'',email:sp.email||'',address:sp.address||''}}setD(po);setPrev(null);clearAct()}},[act]);
  useEffect(()=>{if(req&&req.openId&&req.tab==='po'){const x=list.find(y=>y.id===req.openId);if(x){setPrev(null);setD(x)}clearReq()}},[req]);
  const[pay,setPay]=useState({date:today(),method:'Check',reference:'',amount:''});
  const proj=id=>data.projects.find(p=>p.id===id),paidOf=o=>data.expenses.filter(e=>e.poId===o.id).reduce((a,e)=>a+(+e.amount||0),0);
  if(prev)return <PMPreview kind="po" rec={prev} project={proj(prev.projectId)} back={()=>setPrev(null)}/>;
  if(d){
    const it=(i,k,v)=>setD(o=>({...o,items:o.items.map((x,n)=>n===i?{...x,[k]:v}:x)})),pickPart=(i,id)=>{const pt=data.parts.find(x=>x.id===id);setD(o=>({...o,items:o.items.map((x,n)=>n===i?{...x,partId:id,...(pt?{description:`${pt.number} — ${pt.desc}`,unitCost:pt.stdCost||x.unitCost,category:'Materials'}:{})}:x)}))},vf=k=>e=>setD({...d,vendor:{...d.vendor,[k]:e.target.value}}),f=k=>e=>setD({...d,[k]:e.target.value});
    const saved=list.some(x=>x.id===d.id),total=poTotal(d),paid=paidOf(d),pays=data.expenses.filter(e=>e.poId===d.id);
    const recordPay=()=>{const a=+pay.amount;if(!(a>0))return;const e={id:uid(),date:pay.date,vendor:d.vendor.name,category:CAT2EXP[d.items[0]?.category]||'Materials',description:`PO #${d.number} payment`,amount:a,invoiceId:'',projectId:d.projectId||'',poId:d.id,method:pay.method,reference:pay.reference,notes:''};update({expenses:[e,...data.expenses],...log(`Paid ${money(a)} on PO #${d.number}`)});setPay({...pay,reference:'',amount:''})};
    return <><div className="bar"><h2>Purchase order #{d.number}</h2><div className="actions"><button onClick={()=>setD(null)}>Close</button><button onClick={()=>{save(d);setPrev(d)}}>Save & preview</button><button className="orange" onClick={()=>save(d)}>Save</button></div></div>
      <section className="grid"><div className="card"><h2>Vendor</h2><Field label="Choose from vendor database"><select value={d.supplierId||''} onChange={e=>{const sp=data.suppliers.find(x=>x.id===e.target.value);setD(sp?{...d,supplierId:sp.id,vendor:{name:sp.name,contact:sp.contact||'',phone:sp.phone||'',email:sp.email||'',address:sp.address||''}}:{...d,supplierId:''})}}><option value="">Type the vendor below</option>{data.suppliers.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field><Field label="Vendor name"><input value={d.vendor.name} onChange={vf('name')}/></Field><div className="twos"><Field label="Contact"><input value={d.vendor.contact} onChange={vf('contact')}/></Field><Field label="Phone"><input value={d.vendor.phone} onChange={vf('phone')}/></Field></div><div className="twos"><Field label="Email"><input value={d.vendor.email} onChange={vf('email')}/></Field><Field label="Address"><input value={d.vendor.address} onChange={vf('address')}/></Field></div></div>
        <div className="card"><h2>Order details</h2><ProjectPick value={d.projectId} onChange={v=>setD({...d,projectId:v})}/><div className="twos"><Field label="PO date"><input type="date" value={d.date} onChange={f('date')}/></Field><Field label="Delivery needed by"><input type="date" value={d.delivery} onChange={f('delivery')}/></Field></div><Field label="Status"><select value={d.status} onChange={f('status')}>{PO_STATUS.map(x=><option key={x}>{x}</option>)}</select></Field></div></section>
      <section className="card"><h2>Items</h2><table className="items"><thead><tr><th>Part</th><th>Category</th><th>Description</th><th>Qty.</th><th>Unit cost</th><th>Amount</th><th></th></tr></thead><tbody>{d.items.map((x,i)=><tr key={x.id}><td><select value={x.partId||''} onChange={e=>pickPart(i,e.target.value)}><option value="">Free text</option>{data.parts.map(pt=><option key={pt.id} value={pt.id}>{pt.number}</option>)}</select></td><td><select value={x.category} onChange={e=>it(i,'category',e.target.value)}>{PO_CATS.map(c=><option key={c}>{c}</option>)}</select></td><td><input value={x.description} onChange={e=>it(i,'description',e.target.value)}/></td><td><input type="number" value={x.qty} onChange={e=>it(i,'qty',e.target.value)}/></td><td><input type="number" step=".01" value={x.unitCost} onChange={e=>it(i,'unitCost',e.target.value)}/></td><td>{money((+x.qty||0)*(+x.unitCost||0))}</td><td><button className="remove" onClick={()=>setD(o=>({...o,items:o.items.filter((_,n)=>n!==i)}))}>×</button></td></tr>)}</tbody></table>
        <div className="adds"><button onClick={()=>setD(o=>({...o,items:[...o.items,{id:uid(),category:'Materials',description:'',qty:1,unitCost:''}]}))}>+ Item</button></div></section>
      {saved&&<ReceivePanel po={d} data={data} update={update} log={log} setPo={setD}/>}
      <section className="grid"><div className="card"><h2>Notes & vendor payments</h2><Field label="Notes / delivery instructions"><textarea value={d.notes} onChange={f('notes')}/></Field>
        {saved?<><h3>Payments to this vendor</h3><table><thead><tr><th>Date</th><th>Method</th><th>Reference</th><th>Amount</th></tr></thead><tbody>{pays.map(e=><tr key={e.id}><td>{fd(e.date)}</td><td>{e.method||'—'}</td><td>{e.reference||'—'}</td><td>{money(e.amount)}</td></tr>)}</tbody></table>
          <div className="payment"><input type="date" value={pay.date} onChange={e=>setPay({...pay,date:e.target.value})}/><select value={pay.method} onChange={e=>setPay({...pay,method:e.target.value})}>{METHODS.map(m=><option key={m}>{m}</option>)}</select><input placeholder="Reference" value={pay.reference} onChange={e=>setPay({...pay,reference:e.target.value})}/><input type="number" placeholder="Amount" value={pay.amount} onChange={e=>setPay({...pay,amount:e.target.value})}/><button className="orange" onClick={recordPay}>Record payment</button></div>
          <p className="caption">Each payment is also added to Financial Tracking › Expenses and to the project's money out.</p></>:<p className="caption">Save the purchase order to record vendor payments.</p>}</div>
        <div className="total"><Field label="Shipping / other charges"><input type="number" step=".01" value={d.shipping} onChange={f('shipping')}/></Field><p>Items <b>{money(total-(+d.shipping||0))}</b></p><h2>Total <b>{money(total)}</b></h2><p>Paid to vendor <b>{money(paid)}</b></p><h2 className="balance">Balance owed <b>{money(Math.max(total-paid,0))}</b></h2></div></section></>;
  }
  return <><div className="bar"><p className="caption">Orders placed with vendors, filed by project. Payments you record flow into Expenses and the project's cash flow. Create one with + Purchase Order in the left column.</p></div>
    <FolderList label="Purchase Orders" items={list} groupOf={o=>proj(o.projectId)?.name} empty="No purchase orders yet." extra={money(list.reduce((a,o)=>a+(o.status==='Cancelled'?0:Math.max(0,poTotal(o)-paidOf(o))),0))+' owed'} head={['Purchase order','Vendor','Date','Status','Total','Paid','Balance']}
      row={o=>{const t=poTotal(o),pd=paidOf(o);return <tr key={o.id} className="doc"><td><b>#{o.number}</b></td><td>{o.vendor.name||'—'}</td><td>{fd(o.date)}</td><td>{o.status}</td><td>{money(t)}</td><td>{money(pd)}</td><td>{t-pd>0.005&&o.status!=='Cancelled'?<b className="balance">{money(t-pd)}</b>:'—'}</td><td><button className="text" onClick={()=>setD(o)}>Open</button><button className="text" onClick={()=>setPrev(o)}>Print</button><button className="text danger" onClick={()=>remove(o)}>Delete</button></td></tr>}}/></>;
}
function RFQTab({data,update,log,trashIt,setTab,act,clearAct,req,clearReq}){
  const{list,d,setD,prev,setPrev,save,remove}=usePM(data,update,log,trashIt,'rfqs','rfq','RFQ');
  useEffect(()=>{if(req&&req.openId&&req.tab==='rfq'){const x=list.find(y=>y.id===req.openId);if(x){setPrev(null);setD(x)}clearReq()}},[req]);
  useEffect(()=>{if(act&&act.type==='rfq'){setD(blankRFQ(list));setPrev(null);clearAct()}},[act]);
  const proj=id=>data.projects.find(p=>p.id===id);
  if(prev)return <PMPreview kind="rfq" rec={prev} project={proj(prev.projectId)} back={()=>setPrev(null)}/>;
  if(d){
    const f=k=>e=>setD({...d,[k]:e.target.value}),it=(i,k,v)=>setD(o=>({...o,items:o.items.map((x,n)=>n===i?{...x,[k]:v}:x)})),vn=(i,k,v)=>setD(o=>({...o,vendors:o.vendors.map((x,n)=>n===i?{...x,[k]:v}:x)}));
    const quoted=d.vendors.filter(v=>+v.quote>0),low=quoted.length?Math.min(...quoted.map(v=>+v.quote)):0,aw=d.vendors.find(v=>v.id===d.awarded);
    const makePO=()=>{const po={...blankPO(data.purchaseOrders),projectId:d.projectId,vendor:{name:aw.name,contact:'',phone:aw.phone||'',email:aw.email||'',address:''},notes:`From RFQ #${d.number}: ${d.subject}`,
      items:+aw.quote>0?[{id:uid(),category:'Materials',description:`Per quote: ${d.subject||d.scope||'RFQ #'+d.number}`,qty:1,unitCost:+aw.quote}]:d.items.filter(x=>x.description).map(x=>({id:uid(),category:'Materials',description:x.description,qty:x.qty,unitCost:''}))};
      update({purchaseOrders:[po,...data.purchaseOrders],rfqs:data.rfqs.some(x=>x.id===d.id)?data.rfqs.map(x=>x.id===d.id?{...d,poNumber:po.number}:x):[{...d,poNumber:po.number},...data.rfqs],...log(`Created PO #${po.number} from RFQ #${d.number}`)});setD(null);setTab('po');hpfAlert(`Purchase order #${po.number} was created. Open it under Purchase Orders to finish it.`)};
    return <><div className="bar"><h2>RFQ #{d.number}</h2><div className="actions"><button onClick={()=>setD(null)}>Close</button><button onClick={()=>{save(d);setPrev(d)}}>Save & preview</button><button className="orange" onClick={()=>save(d)}>Save</button></div></div>
      <section className="grid"><div className="card"><h2>Request</h2><Field label="Subject"><input value={d.subject} onChange={f('subject')}/></Field><ProjectPick value={d.projectId} onChange={v=>setD({...d,projectId:v})}/><Field label="Scope / description"><textarea value={d.scope} onChange={f('scope')}/></Field></div>
        <div className="card"><h2>Details</h2><div className="twos"><Field label="Date issued"><input type="date" value={d.date} onChange={f('date')}/></Field><Field label="Quotes due"><input type="date" value={d.due} onChange={f('due')}/></Field></div><Field label="Status"><select value={d.status} onChange={f('status')}>{RFQ_STATUS.map(x=><option key={x}>{x}</option>)}</select></Field>{d.poNumber&&<p className="notice">Purchase order #{d.poNumber} was created from this RFQ.</p>}</div></section>
      <section className="card"><h2>Items to quote</h2><table className="items"><thead><tr><th>Description</th><th>Qty.</th><th>Unit</th><th></th></tr></thead><tbody>{d.items.map((x,i)=><tr key={x.id}><td><input value={x.description} onChange={e=>it(i,'description',e.target.value)}/></td><td><input type="number" value={x.qty} onChange={e=>it(i,'qty',e.target.value)}/></td><td><input value={x.unit} onChange={e=>it(i,'unit',e.target.value)}/></td><td><button className="remove" onClick={()=>setD(o=>({...o,items:o.items.filter((_,n)=>n!==i)}))}>×</button></td></tr>)}</tbody></table><div className="adds"><button onClick={()=>setD(o=>({...o,items:[...o.items,{id:uid(),description:'',qty:1,unit:'ea'}]}))}>+ Item</button></div></section>
      <section className="card chartCard"><h2>Vendors & quotes</h2><table className="items"><thead><tr><th>Vendor</th><th>Email</th><th>Phone</th><th>Status</th><th>Quote total</th><th>Notes</th><th></th></tr></thead><tbody>{d.vendors.map((v,i)=><tr key={v.id} className={d.awarded===v.id?'owed':''}><td><input value={v.name} onChange={e=>vn(i,'name',e.target.value)}/></td><td><input value={v.email} onChange={e=>vn(i,'email',e.target.value)}/></td><td><input value={v.phone} onChange={e=>vn(i,'phone',e.target.value)}/></td><td><select value={v.status} onChange={e=>vn(i,'status',e.target.value)}><option>Invited</option><option>Quoted</option><option>Declined</option></select></td><td><input type="number" step=".01" value={v.quote} onChange={e=>vn(i,'quote',e.target.value)}/>{+v.quote>0&&+v.quote===low&&quoted.length>1&&<small>Lowest</small>}</td><td><input value={v.notes} onChange={e=>vn(i,'notes',e.target.value)}/></td><td><button className="text" onClick={()=>setD({...d,awarded:d.awarded===v.id?'':v.id,status:d.awarded===v.id?d.status:'Awarded'})}>{d.awarded===v.id?'Awarded ✓':'Award'}</button><button className="remove" onClick={()=>setD(o=>({...o,vendors:o.vendors.filter((_,n)=>n!==i)}))}>×</button></td></tr>)}</tbody></table>
        <div className="adds"><button onClick={()=>setD(o=>({...o,vendors:[...o.vendors,{id:uid(),name:'',email:'',phone:'',status:'Invited',quote:'',notes:''}]}))}>+ Vendor</button>{aw&&<button className="orange" onClick={makePO}>Create purchase order from {aw.name||'awarded vendor'}</button>}</div></section></>;
  }
  return <><div className="bar"><p className="caption">Ask vendors to price a scope of work, compare their quotes, then award and turn the winner into a purchase order. Create one with + RFQ in the left column.</p></div>
    <FolderList label="RFQs" items={list} groupOf={r=>proj(r.projectId)?.name} empty="No RFQs yet." head={['RFQ','Subject','Quotes due','Status','Quotes','Lowest']}
      row={r=>{const q=r.vendors.filter(v=>+v.quote>0);return <tr key={r.id} className="doc"><td><b>#{r.number}</b></td><td>{r.subject||'—'}</td><td>{fd(r.due)||'—'}</td><td>{r.status}</td><td>{q.length} of {r.vendors.length}</td><td>{q.length?money(Math.min(...q.map(v=>+v.quote))):'—'}</td><td><button className="text" onClick={()=>setD(r)}>Open</button><button className="text" onClick={()=>setPrev(r)}>Print</button><button className="text danger" onClick={()=>remove(r)}>Delete</button></td></tr>}}/></>;
}
function RFITab({data,update,log,trashIt,act,clearAct,req,clearReq}){
  const{list,d,setD,prev,setPrev,save,remove}=usePM(data,update,log,trashIt,'rfis','rfi','RFI');
  useEffect(()=>{if(req&&req.openId&&req.tab==='rfi'){const x=list.find(y=>y.id===req.openId);if(x){setPrev(null);setD(x)}clearReq()}},[req]);
  useEffect(()=>{if(act&&act.type==='rfi'){setD(blankRFI(list));setPrev(null);clearAct()}},[act]);
  const proj=id=>data.projects.find(p=>p.id===id);
  if(prev)return <PMPreview kind="rfi" rec={prev} project={proj(prev.projectId)} back={()=>setPrev(null)}/>;
  if(d){const f=k=>e=>setD({...d,[k]:e.target.value}),tf=k=>e=>setD({...d,to:{...d.to,[k]:e.target.value}});
    return <><div className="bar"><h2>RFI #{d.number}</h2><div className="actions"><button onClick={()=>setD(null)}>Close</button><button onClick={()=>{save(d);setPrev(d)}}>Save & preview</button><button className="orange" onClick={()=>save(d)}>Save</button></div></div>
      <section className="grid"><div className="card"><h2>Question</h2><Field label="Subject"><input value={d.subject} onChange={f('subject')}/></Field><ProjectPick value={d.projectId} onChange={v=>setD({...d,projectId:v})}/><Field label="Question / information needed"><textarea value={d.question} onChange={f('question')}/></Field></div>
        <div className="card"><h2>Directed to</h2><div className="twos"><Field label="Name"><input value={d.to.name} onChange={tf('name')}/></Field><Field label="Company"><input value={d.to.company} onChange={tf('company')}/></Field></div><Field label="Email"><input value={d.to.email} onChange={tf('email')}/></Field>
          <div className="twos"><Field label="Date issued"><input type="date" value={d.date} onChange={f('date')}/></Field><Field label="Response needed by"><input type="date" value={d.due} onChange={f('due')}/></Field></div><div className="twos"><Field label="Priority"><select value={d.priority} onChange={f('priority')}><option>Low</option><option>Normal</option><option>High</option><option>Urgent</option></select></Field><Field label="Status"><select value={d.status} onChange={f('status')}>{RFI_STATUS.map(x=>x).map(x=><option key={x}>{x}</option>)}</select></Field></div></div></section>
      <section className="card chartCard"><h2>Response</h2><Field label="Response"><textarea value={d.response} onChange={f('response')}/></Field><div className="form4"><Field label="Date answered"><input type="date" value={d.responseDate} onChange={f('responseDate')}/></Field><Field label="Cost impact ($)"><input type="number" step=".01" value={d.costImpact} onChange={f('costImpact')}/></Field><Field label="Schedule impact (days)"><input type="number" value={d.scheduleImpact} onChange={f('scheduleImpact')}/></Field></div></section></>;}
  const late=r=>r.status==='Open'&&r.due&&r.due<today();
  return <><div className="bar"><p className="caption">Questions sent to the owner, designer or inspector, with their answers and any cost or schedule impact. Create one with + RFI in the left column.</p></div>
    <FolderList label="RFIs" items={list} groupOf={r=>proj(r.projectId)?.name} empty="No RFIs yet." head={['RFI','Subject','Directed to','Needed by','Status','Cost impact']}
      row={r=><tr key={r.id} className={'doc'+(late(r)?' owed':'')}><td><b>#{r.number}</b></td><td>{r.subject||'—'}<small>{r.priority} priority</small></td><td>{r.to.name||r.to.company||'—'}</td><td>{fd(r.due)||'—'}{late(r)&&<span className="badge">overdue</span>}</td><td>{r.status}</td><td>{+r.costImpact?money(r.costImpact):'—'}</td><td><button className="text" onClick={()=>setD(r)}>Open</button><button className="text" onClick={()=>setPrev(r)}>Print</button><button className="text danger" onClick={()=>remove(r)}>Delete</button></td></tr>}/></>;
}
function PMPreview({kind,rec,project,back}){
  const B=useContext(Co),isPO=kind==='po',isRFQ=kind==='rfq',title=isPO?'Purchase Order':isRFQ?'Request for Quotation':'Request for Information';
  const email=isPO?rec.vendor.email:isRFQ?rec.vendors.map(v=>v.email).filter(Boolean).join(','):rec.to.email;
  return <main className="preview"><div className="bar"><button onClick={back}>← Back</button><PdfButtons name={`${title} ${rec.number}`} client={project?.name||'Projects'} to={email} subject={`${B.name} ${title} #${rec.number}`} body={`Hello,\n\nAttached is ${title.toLowerCase()} #${rec.number}${project?` for ${project.name}`:''}.\n\nThank you,\n${B.name}\n${B.phone}`}/></div>
    <article className="paper"><div className="paperHead"><div><h1>{B.name}</h1><p>{B.address}<br/>{B.phone} · {B.email}</p></div><div><h2>{title}</h2><b>#{rec.number}</b><p>Date: {fd(rec.date)}{rec.due&&<><br/>{isRFQ?'Quotes due':'Response needed by'}: {fd(rec.due)}</>}{rec.delivery&&<><br/>Delivery needed by: {fd(rec.delivery)}</>}</p></div></div>
      <div className="bill">{isPO&&<><h3>Vendor</h3><b>{rec.vendor.name||'—'}</b><p>{rec.vendor.contact}<br/>{rec.vendor.address}<br/>{rec.vendor.phone} {rec.vendor.email}</p></>}
        {kind==='rfi'&&<><h3>To</h3><b>{rec.to.name||'—'}</b><p>{rec.to.company}<br/>{rec.to.email}</p></>}
        {project&&<p><b>Project:</b> {project.name}{project.address?` · ${project.address}`:''}</p>}{rec.subject&&<p><b>Subject:</b> {rec.subject}</p>}{kind==='rfi'&&<p><b>Priority:</b> {rec.priority}</p>}</div>
      {isPO&&<><table><thead><tr><th>Category</th><th>Description</th><th>Qty.</th><th>Unit cost</th><th>Amount</th></tr></thead><tbody>{rec.items.map(x=><tr key={x.id}><td>{x.category}</td><td>{x.description}</td><td>{x.qty}</td><td>{money(x.unitCost)}</td><td>{money((+x.qty||0)*(+x.unitCost||0))}</td></tr>)}</tbody></table><div className="space"/>
        <div className="paperBottom"><div><h3>Notes</h3><p>{rec.notes}</p></div><div className="total">{+rec.shipping>0&&<p>Shipping / other <b>{money(rec.shipping)}</b></p>}<h2>Total <b>{money(poTotal(rec))}</b></h2></div></div></>}
      {isRFQ&&<><h3>Scope of work</h3><p>{rec.scope}</p><table><thead><tr><th>Item</th><th>Qty.</th><th>Unit</th></tr></thead><tbody>{rec.items.map(x=><tr key={x.id}><td>{x.description}</td><td>{x.qty}</td><td>{x.unit}</td></tr>)}</tbody></table><p>Please reply with your total price, lead time and terms{rec.due?` by ${fd(rec.due)}`:''}.</p></>}
      {kind==='rfi'&&<><h3>Question</h3><p>{rec.question}</p>{(rec.response||rec.responseDate)&&<><h3>Response{rec.responseDate?` (${fd(rec.responseDate)})`:''}</h3><p>{rec.response}</p></>}{(+rec.costImpact||+rec.scheduleImpact)?<p><b>Cost impact:</b> {money(rec.costImpact)} · <b>Schedule impact:</b> {rec.scheduleImpact||0} days</p>:null}</>}
      <div className="space"/>{isPO&&<div className="sig"><div>Authorized by / date</div><div>Vendor acknowledgement / date</div></div>}
      <footer>{B.name} · {B.address} · {B.phone} · {B.email}</footer></article></main>;
}
function SheetTab({data,update,log,pid,newEstimateFor}){
  const p=data.projects.find(x=>x.id===pid),[sh,setSh]=useState(null);
  useEffect(()=>{setSh(p?structuredClone(p.sheet||{lines:[],contingency:5,markup:20}):null)},[pid]);
  if(!p||!sh)return <p className="notice">Choose a project above (or create one on the Projects tab) to build its estimate sheet.</p>;
  const F=pf(p,data),T=sheetTotals(sh),dirty=JSON.stringify(sh)!==JSON.stringify(p.sheet),ln=(i,k,v)=>setSh(o=>({...o,lines:o.lines.map((x,n)=>n===i?{...x,[k]:v}:x)}));
  const est={},act={},com={};SHEET_CATS.forEach(c=>{est[c]=0;act[c]=0;com[c]=0});
  sh.lines.forEach(l=>{est[l.category]=(est[l.category]||0)+(+l.qty||0)*(+l.cost||0)});F.outs.forEach(x=>{act[x.cat]+=x.amount});
  F.pos.forEach(({o,total,paid})=>{const r=total?Math.max(0,total-paid)/total:0;o.items.forEach(x=>{com[x.category]=(com[x.category]||0)+(+x.qty||0)*(+x.unitCost||0)*r})});
  const fc=SHEET_CATS.reduce((a,c)=>a+Math.max(est[c],act[c]+com[c]),0),priceEff=T.price>0?T.price:(+p.contract||0),price=Math.max(priceEff,F.billed);
  return <>
    <section className="metrics"><Metric value={money(T.direct)} label="Direct cost (lines)"/><Metric value={money(T.cont)} label={`Contingency (${sh.contingency||0}%)`}/><Metric value={money(T.cost)} label="Total estimated cost"/><Metric value={money(T.markup)} label={`Overhead & profit (${sh.markup||0}%)`}/><Metric value={money(priceEff)} label={T.price>0?'Estimated price to customer':'Contract value (from estimate)'}/></section>
    <section className="card chartCard"><h2>Estimate lines</h2>
      <div className="pricing"><PctField label="Contingency" hint="Added to total cost for surprises" value={sh.contingency} onChange={v=>setSh({...sh,contingency:v})}/><PctField label="Markup" hint="Overhead & profit on top of cost plus contingency" value={sh.markup} onChange={v=>setSh({...sh,markup:v})}/></div>
      <table className="items"><thead><tr><th>Category</th><th>Description</th><th>Qty.</th><th>Unit</th><th>Unit cost</th><th>Amount</th><th></th></tr></thead><tbody>{sh.lines.map((l,i)=><tr key={l.id}><td><select value={l.category} onChange={e=>ln(i,'category',e.target.value)}>{SHEET_CATS.map(c=><option key={c}>{c}</option>)}</select></td><td><input value={l.description} onChange={e=>ln(i,'description',e.target.value)}/></td><td><input type="number" value={l.qty} onChange={e=>ln(i,'qty',e.target.value)}/></td><td><input value={l.unit} onChange={e=>ln(i,'unit',e.target.value)}/></td><td><input type="number" step=".01" value={l.cost} onChange={e=>ln(i,'cost',e.target.value)}/></td><td>{money((+l.qty||0)*(+l.cost||0))}</td><td><button className="remove" onClick={()=>setSh(o=>({...o,lines:o.lines.filter((_,n)=>n!==i)}))}>×</button></td></tr>)}</tbody></table>
      <div className="adds"><button onClick={()=>setSh(o=>({...o,lines:[...o.lines,{id:uid(),category:'Materials',description:'',qty:1,unit:'ea',cost:''}]}))}>+ Line</button><button className="orange" disabled={!dirty} onClick={()=>{update({projects:data.projects.map(x=>x.id===p.id?{...x,sheet:sh}:x),...log(`Updated estimate sheet for ${p.name}`)})}}>{dirty?'Save sheet':'Saved'}</button><button onClick={()=>newEstimateFor({...p,sheet:sh})}>Create customer estimate</button></div></section>
    <section className="panel chartCard"><h2>Estimate vs. actual by category</h2><table><thead><tr><th>Category</th><th>Estimated cost</th><th>Committed (open POs)</th><th>Actual spent</th><th>Remaining</th><th>Used</th></tr></thead><tbody>
      {SHEET_CATS.map(c=>{const rem=est[c]-act[c]-com[c];return <tr key={c} className={rem<-0.005?'owed':''}><td>{c}</td><td>{money(est[c])}</td><td>{money(com[c])}</td><td>{money(act[c])}</td><td><b>{money(rem)}</b></td><td>{est[c]?Math.round((act[c]+com[c])/est[c]*100)+'%':(act[c]+com[c]>0?'unbudgeted':'—')}</td></tr>})}
      <tr><td><b>Total</b></td><td><b>{money(SHEET_CATS.reduce((a,c)=>a+est[c],0))}</b></td><td><b>{money(F.committed)}</b></td><td><b>{money(F.spent)}</b></td><td><b>{money(SHEET_CATS.reduce((a,c)=>a+est[c]-act[c]-com[c],0))}</b></td><td></td></tr></tbody></table><p className="caption">Estimated cost is the sheet's direct cost before contingency. Labor actuals come from time-clock hours on this project's work orders.</p></section>
    <section className="metrics"><Metric value={money(F.billed)} label="Billed to customer"/><Metric value={money(F.received)} label="Received"/><Metric value={money(F.billed-F.received)} label="Still owed by customer"/><Metric value={money(F.spent)} label="Spent so far"/><Metric value={money(F.received-F.spent)} label="Profit to date (received − spent)"/><Metric value={money(fc)} label="Forecast final cost"/><Metric value={money(price-fc)} label="Forecast profit"/></section></>;
}
function FinTab({data,pid,update}){
  const p=data.projects.find(x=>x.id===pid);
  const[lab,setLab]=useState(false),[exp,setExp]=useState(true),[flt,setFlt]=useState('all'),[q,setQ]=useState(''),[from,setFrom]=useState(''),[to,setTo]=useState('');
  if(!p)return <p className="notice">Choose a project above to see its money in, money out and cash flow.</p>;
  const F=pf(p,data),poNo=id=>(data.purchaseOrders.find(o=>o.id===id)||{}).number,ord={in:0,out:1,labor:2},key=r=>r.date||'9999',cmp=(a,b)=>key(a)<key(b)?-1:key(a)>key(b)?1:ord[a.kind]-ord[b.kind];
  const rows=[...F.ins.map(x=>({date:x.date,kind:'in',type:'Customer payment',what:x.ref||x.desc,party:x.party,inn:x.amount,out:0,tax:x.tax||0})),
    ...F.outs.filter(x=>x.cat!=='Labor').map(x=>({date:x.date,kind:'out',type:x.poId?'Vendor payment':'Expense',what:x.poId&&poNo(x.poId)?`PO #${poNo(x.poId)} · ${x.desc}`:x.desc,party:x.party,inn:0,out:x.amount})),
    ...(lab?F.labor.map(x=>({date:x.date,kind:'labor',type:'Labor (not cash)',what:x.desc.replace(/^Labor · /,''),party:'Time clock',inn:0,out:x.amount})):[])].sort(cmp);
  let run=0;rows.forEach(r=>{run+=r.inn-r.out;r.run=run});const cashNow=run;
  const cashOut=F.outs.filter(x=>x.cat!=='Labor').reduce((a,x)=>a+x.amount,0),salesTax=F.ins.reduce((a,x)=>a+(x.tax||0),0),net=F.received-cashOut;
  const ql=q.toLowerCase(),vis=rows.filter(r=>(flt==='all'||(flt==='in'?r.kind==='in':r.kind!=='in'))&&(!from||(r.date||'')>=from)&&(!to||(r.date||'')<=to)&&(!ql||(r.type+r.what+r.party).toLowerCase().includes(ql)));
  const groups=[];vis.forEach(r=>{const k=(r.date||'').slice(0,7)||'none';let g=groups[groups.length-1];if(!g||g.k!==k){g={k,rows:[],inn:0,out:0};groups.push(g)}g.rows.push(r);g.inn+=r.inn;g.out+=r.out});
  const tIn=vis.reduce((a,r)=>a+r.inn,0),tOut=vis.reduce((a,r)=>a+r.out,0),td=today();
  const ex=[];F.invs.forEach(d=>{const t=sum(d);if(t.balance>0.005)ex.push({date:d.due||addDays(d.date,30),kind:'in',type:'Invoice due',what:`Invoice #${d.number}`,party:d.customer.name,inn:t.balance,out:0})});
  F.pos.forEach(({o,total,paid})=>{const rem=total-paid;if(rem>0.005)ex.push({date:o.delivery||addDays(o.date,30),kind:'out',type:'Vendor balance due',what:`PO #${o.number}`,party:o.vendor.name,inn:0,out:rem})});
  ex.sort(cmp);let pr=cashNow;ex.forEach(r=>{pr+=r.inn-r.out;r.run=pr});
  const flow=cashFlow({ins:rows.filter(r=>r.kind==='in').map(r=>({date:r.date,amount:r.inn})),outs:rows.filter(r=>r.kind!=='in').map(r=>({date:r.date,amount:r.out}))});
  const vend={};F.pos.forEach(({o,total})=>{const k=(o.vendor.name||'(no name)').trim();(vend[k]=vend[k]||{name:k,pos:0,ordered:0,paid:0}).pos++;vend[k].ordered+=total});
  F.outs.filter(x=>x.party&&x.party!=='Time clock').forEach(x=>{const k=x.party.trim();(vend[k]=vend[k]||{name:k,pos:0,ordered:0,paid:0}).paid+=x.amount});
  const vrows=Object.values(vend).sort((a,b)=>b.paid-a.paid),mlabel=k=>k==='none'?'No date':`${MON[+k.slice(5)-1]} ${k.slice(0,4)}`;
  const exportCsv=()=>csv(`cash-flow-ledger-${p.name.replace(/[^A-Za-z0-9]+/g,'-')}.csv`,[['Date','Type','Description','Party','Money in','Money out','Balance'],...vis.map(r=>[r.date||'',r.type,r.what,r.party||'',r.inn?r.inn.toFixed(2):'',r.out?r.out.toFixed(2):'',r.run.toFixed(2)])]);
  return <>
    <section className="metrics"><Metric value={money(F.received)} label="Money in (received)"/><Metric value={money(cashOut)} label="Cash paid out"/><Metric value={money(net)} label="Net cash position"/><Metric value={money(F.laborCost)} label={`Labor cost (${F.laborHours.toFixed(1)} h) · not cash`}/><Metric value={money(net-F.laborCost)} label="Profit after labor"/><Metric value={money(F.billed)} label="Billed to customer"/><Metric value={money(F.billed-F.received)} label="Still owed by customer"/><Metric value={money(F.committed)} label="Open vendor commitments"/><Metric value={money(salesTax)} label="Sales tax inside money received"/></section>
    {F.unrated>0&&<p className="notice">{F.unrated} time {F.unrated===1?'entry has':'entries have'} no labor rate, so {F.unrated===1?'it shows':'they show'} as $0. Set a labor cost rate for the employee on the Employee page.</p>}<p className="caption">Labor comes from time-clock hours charged to this project, or to a work order, invoice or estimate tied to it. It is a cost to the project, not cash leaving the bank, so it is kept out of the cash figures and shown separately.</p>
    <div className="split"><section className="card"><h2>Money in vs. money out</h2><HBars rows={[{label:'Money in',v:F.received,color:'var(--c0)'},{label:'Cash out',v:cashOut,color:'var(--c1)'},...(F.laborCost>0?[{label:'Labor (not cash)',v:F.laborCost,color:'var(--c3)'}]:[]),{label:'Billed',v:F.billed,color:'var(--c2)'}]}/><p className="caption">Net cash: <b>{money(net)}</b> · {net>=0?'The project is cash-positive.':'You have paid out more than you have collected.'}</p></section>
      <section className="card"><h2>Cash flow through the project</h2>{flow.length?<Lines data={flow} names={['Money in (cumulative)','Money out (cumulative)','Net cash position']}/>:<div className="empty">No payments or costs are linked to this project yet.</div>}</section></div>
    <TimePanel data={data} update={update} projectId={p.id} isOwner={true}/>
    <section className="panel chartCard"><h2>Vendor payments</h2><table><thead><tr><th>Vendor</th><th>Purchase orders</th><th>Ordered</th><th>Paid</th><th>Balance owed</th></tr></thead><tbody>{vrows.map(v=><tr key={v.name}><td><b>{v.name}</b></td><td>{v.pos}</td><td>{money(v.ordered)}</td><td>{money(v.paid)}</td><td>{v.ordered-v.paid>0.005?<b className="balance">{money(v.ordered-v.paid)}</b>:'—'}</td></tr>)}</tbody></table>{!vrows.length&&<div className="empty">No vendor orders or payments for this project.</div>}</section>
    <section className="panel chartCard ledger"><div className="bar"><h2>Cash flow ledger</h2><div className="actions"><button onClick={exportCsv}>Export CSV</button><button onClick={()=>window.dispatchEvent(new CustomEvent('hpf-preview',{detail:{sel:'.ledger',title:`Cash flow ledger · ${p.name}`}}))}>Print preview</button></div></div>
      <div className="lfilters"><select aria-label="Show" value={flt} onChange={e=>setFlt(e.target.value)}><option value="all">All entries</option><option value="in">Money in only</option><option value="out">Money out only</option></select><input type="text" placeholder="Search description or name" value={q} onChange={e=>setQ(e.target.value)}/><label className="caption" style={{margin:0}}>From <input type="date" value={from} onChange={e=>setFrom(e.target.value)}/></label><label className="caption" style={{margin:0}}>To <input type="date" value={to} onChange={e=>setTo(e.target.value)}/></label><label className="check"><input type="checkbox" checked={lab} onChange={e=>setLab(e.target.checked)}/>Include labor cost (not cash)</label><label className="check"><input type="checkbox" checked={exp} onChange={e=>setExp(e.target.checked)}/>Show expected cash</label></div>
      <p className="caption">Actual money received and paid, oldest first, in monthly groups. The balance runs across every entry, so filtering never changes it. Customer payments include sales tax, noted on each line.</p>
      <table><thead><tr><th>Date</th><th>Type</th><th>Description</th><th>Name</th><th>Money in</th><th>Money out</th><th>Balance</th></tr></thead><tbody>
        {groups.map(g=><React.Fragment key={g.k}><tr className="mhead"><td colSpan="4"><b>{mlabel(g.k)}</b></td><td><b>{money(g.inn)}</b></td><td><b>{money(g.out)}</b></td><td><b>{money(g.inn-g.out)}</b> net</td></tr>
          {g.rows.map((r,k)=><tr key={k} className={r.kind==='labor'?'dim':''}><td>{r.date?fd(r.date):'No date'}</td><td>{r.type}</td><td>{r.what}{r.kind==='in'&&r.tax>0.005&&<small>includes {money(r.tax)} sales tax</small>}</td><td>{r.party||'—'}</td><td>{r.inn?money(r.inn):''}</td><td>{r.out?money(r.out):''}</td><td><b className={r.run<0?'balance':''}>{money(r.run)}</b></td></tr>)}</React.Fragment>)}
        {vis.length>0&&<tr className="mtotal"><td colSpan="4"><b>Total · {vis.length} {vis.length===1?'entry':'entries'}</b></td><td><b>{money(tIn)}</b></td><td><b>{money(tOut)}</b></td><td><b>{money(tIn-tOut)}</b> net</td></tr>}</tbody></table>
      {!vis.length&&<div className="empty">{rows.length?'No entries match these filters.':'Nothing recorded yet. Link invoices, expenses, purchase orders and work orders to this project.'}</div>}</section>
    {exp&&ex.length>0&&<section className="panel chartCard ledger"><h2>Expected cash (not paid yet)</h2><p className="caption">Invoices are expected on their due date (30 days after the invoice date if none is set). Vendor balances are expected on the purchase order's delivery date, or 30 days after the PO date. The balance starts from your cash position today, {money(cashNow)}.</p>
      <table><thead><tr><th>Expected</th><th>Type</th><th>Description</th><th>Name</th><th>Money in</th><th>Money out</th><th>Projected balance</th></tr></thead><tbody>{ex.map((r,k)=><tr key={k} className={r.date<td?'owed':''}><td>{fd(r.date)}{r.date<td&&<span className="badge">overdue</span>}</td><td>{r.type}</td><td>{r.what}</td><td>{r.party||'—'}</td><td>{r.inn?money(r.inn):''}</td><td>{r.out?money(r.out):''}</td><td><b className={r.run<0?'balance':''}>{money(r.run)}</b></td></tr>)}</tbody></table></section>}</>;
}
const okDate=v=>/^\d{4}-\d\d-\d\d$/.test(v||'')&&+v.slice(0,4)>=1990&&+v.slice(0,4)<=2100;
function Cell({value,onCommit,as='input',type='text',...rest}){
  const[v,setV]=useState(value??'');useEffect(()=>{setV(value??'')},[value]);
  const P={value:v,onChange:e=>setV(e.target.value),onBlur:()=>{if(String(v)!==String(value??''))onCommit(v)},...rest};
  return as==='textarea'?<textarea {...P}/>:<input type={type} {...P} onKeyDown={e=>{if(e.key==='Enter')e.currentTarget.blur()}}/>;
}
function DateCell({value,onCommit,...rest}){
  const[v,setV]=useState(value||'');useEffect(()=>{setV(value||'')},[value]);
  return <input type="date" {...rest} value={v} onChange={e=>{const x=e.target.value;setV(x);if(okDate(x)&&x!==value)onCommit(x)}} onBlur={()=>{if(!okDate(v))setV(value||'')}}/>;
}
const dnum=iso=>Math.round(Date.UTC(+iso.slice(0,4),+iso.slice(5,7)-1,+iso.slice(8,10))/864e5);
const dstr=n=>{const d=new Date(n*864e5);return d.getUTCFullYear()+'-'+String(d.getUTCMonth()+1).padStart(2,'0')+'-'+String(d.getUTCDate()).padStart(2,'0')};
function parseCsv(t){const rows=[];let r=[],c='',q=false;for(let i=0;i<t.length;i++){const ch=t[i];if(q){if(ch==='"'){if(t[i+1]==='"'){c+='"';i++}else q=false}else c+=ch}else if(ch==='"')q=true;else if(ch===','){r.push(c);c=''}else if(ch==='\n'||ch==='\r'){if(ch==='\r'&&t[i+1]==='\n')i++;r.push(c);c='';if(r.some(x=>x.trim()))rows.push(r);r=[]}else c+=ch}r.push(c);if(r.some(x=>x.trim()))rows.push(r);return rows}
const csvObjects=t=>{const[h,...rs]=parseCsv(t);if(!h)return[];const k=h.map(x=>x.trim().toLowerCase().replace(/[^a-z0-9]/g,''));return rs.map(r=>Object.fromEntries(k.map((x,i)=>[x,(r[i]||'').trim()])))};
const readText=f=>new Promise(res=>{const r=new FileReader();r.onload=()=>res(String(r.result));r.readAsText(f)});
const nextRev=r=>/^\d+$/.test(r||'')?String(+r+1):/^[A-Ya-y]$/.test(r||'')?String.fromCharCode(r.toUpperCase().charCodeAt(0)+1):(r||'A')+'1';
const STC=new WeakMap();
function stockOf(D){const c=STC.get(D.invTx);if(c&&c.r===D.reservations&&c.p===D.purchaseOrders&&c.a===D.parts)return c.v;const v=stockCalc(D);STC.set(D.invTx,{r:D.reservations,p:D.purchaseOrders,a:D.parts,v});return v}
function stockCalc(D){
  const m={},g=id=>m[id]=m[id]||{onHand:0,locs:{},rq:0,rc:0,alloc:0,onOrder:0};
  D.invTx.forEach(t=>{const s=g(t.partId),l=t.location||'MAIN';s.onHand+=t.qty;s.locs[l]=(s.locs[l]||0)+t.qty;if(t.type==='Receipt'&&t.qty>0){s.rq+=t.qty;s.rc+=t.qty*(+t.unitCost||0)}});
  D.reservations.filter(r=>r.status==='Open').forEach(r=>{g(r.partId).alloc+=r.qty});
  D.purchaseOrders.filter(o=>!['Cancelled','Closed','Received'].includes(o.status)).forEach(o=>o.items.forEach(it=>{if(it.partId)g(it.partId).onOrder+=Math.max(0,(+it.qty||0)-(+it.received||0))}));
  D.parts.forEach(p=>{const s=g(p.id);s.avg=s.rq>0?s.rc/s.rq:(+p.stdCost||0);s.value=s.onHand*s.avg;s.avail=s.onHand-s.alloc});
  return m;
}
const bomOf=(D,id)=>D.boms.find(b=>b.partId===id);
function rollCost(D,id,seen=[]){const b=bomOf(D,id),p=D.parts.find(x=>x.id===id);if(!b||!b.lines.length||seen.includes(id))return +p?.stdCost||0;return b.lines.reduce((a,l)=>a+(+l.qty||0)*(1+(+l.scrap||0)/100)*rollCost(D,l.partId,[...seen,id]),0)}
function explode(D,id,qty,level=0,seen=[],out=[]){const b=bomOf(D,id);if(!b||seen.includes(id))return out;b.lines.forEach(l=>{const need=qty*(+l.qty||0)*(1+(+l.scrap||0)/100),sub=!!bomOf(D,l.partId)?.lines.length;out.push({level:level+1,partId:l.partId,need,ref:l.ref,sub});if(sub)explode(D,l.partId,need,level+1,[...seen,id],out)});return out}
function makeWO(D,p,qty,due){
  const bom=D.boms.find(b=>b.partId===p.id),mats=bom?bom.lines.map(l=>{const c=D.parts.find(x=>x.id===l.partId);return `${+(qty*(+l.qty||0)*(1+(+l.scrap||0)/100)).toFixed(3)} × ${c?c.number+' — '+c.desc:'(part)'}`}).join('\n'):'';
  return{...blankWO(D.workOrders),customer:{name:'In-house (stock)',address:'',phone:'',email:''},job:`Make ${qty} × ${p.number}`,description:`Make ${qty} × ${p.number} — ${p.desc}`,scheduled:due||'',status:due?'Scheduled':'New',materials:mats,makePart:{partId:p.id,qty,received:false},tasks:[{id:nid(),text:`Make ${qty} × ${p.number}`,done:false}],notes:'In-house production. Completing this work order adds the finished parts to stock.'};
}
function receiveMade(D,wo){
  const pt=D.parts.find(x=>x.id===wo.makePart.partId),q=+wo.makePart.qty||0,txs=[],notes=[],S=stockOf(D),bom=D.boms.find(b=>b.partId===pt.id);
  (bom?bom.lines:[]).forEach(l=>{const c=D.parts.find(x=>x.id===l.partId);if(!c)return;const need=q*(+l.qty||0)*(1+(+l.scrap||0)/100),st=S[c.id]||{locs:{},onHand:0};
    if(st.onHand<need-1e-9){notes.push(`Not enough ${c.number} on hand (need ${+need.toFixed(3)}, have ${st.onHand}), so it was not issued.`);return}
    let left=need;Object.entries(st.locs).sort((a,b)=>b[1]-a[1]).forEach(([loc,have])=>{if(left<=1e-9||have<=0)return;const take=Math.min(have,left);txs.push({id:nid(),date:today(),partId:c.id,type:'Issue',qty:-take,location:loc,ref:`WO #${wo.number}`,reason:'Used to make '+pt.number,unitCost:0});left-=take})});
  txs.push({id:nid(),date:today(),partId:pt.id,type:'Receipt',qty:q,location:'MAIN',ref:`WO #${wo.number}`,reason:'Made in-house',unitCost:rollCost(D,pt.id)});
  return{txs,msg:notes.join(' ')};
}
function poFromShortages(data,update,log,items){
  if(!items.length)return;
  const mk=items.filter(i=>i.p.make==='House'),buy=items.filter(i=>i.p.make!=='House'),patch={},msgs=[];
  if(buy.length){const by={};buy.forEach(i=>{(by[i.p.supplierId||'']=by[i.p.supplierId||'']||[]).push(i)});
    let list=data.purchaseOrders;const made=[];
    Object.entries(by).forEach(([sid,its])=>{const sp=data.suppliers.find(x=>x.id===sid),po={...blankPO(list),supplierId:sid,vendor:{name:sp?.name||'',contact:sp?.contact||'',phone:sp?.phone||'',email:sp?.email||'',address:sp?.address||''},notes:'Created from inventory shortages / reorder suggestions',
      items:its.map(i=>({id:nid(),partId:i.p.id,category:'Materials',description:`${i.p.number} — ${i.p.desc}`,qty:i.qty,unitCost:+i.p.stdCost||'',received:0}))};list=[po,...list];made.push(po.number)});
    patch.purchaseOrders=list;msgs.push(`${made.length} draft purchase order${made.length===1?'':'s'} (${made.join(', ')})`)}
  if(mk.length){let wos=data.workOrders;const made=[];mk.forEach(i=>{const wo=makeWO({...data,workOrders:wos},i.p,i.qty,'');wos=[wo,...wos];made.push(wo.number)});
    patch.workOrders=wos;msgs.push(`${made.length} work order${made.length===1?'':'s'} to make parts in-house (${made.join(', ')})`)}
  update({...patch,...log(`Created ${msgs.join(' and ')} from shortages`)});
  hpfAlert(`Created ${msgs.join(' and ')}. Purchase orders are under Project Management › Purchase Orders; work orders are under Work Orders.`);
}
function ReceivePanel({po,data,update,log,setPo}){
  const[q,setQ]=useState({});
  const go=()=>{
    const got=po.items.filter(x=>+q[x.id]>0);if(!got.length)return;
    const items=po.items.map(x=>+q[x.id]>0?{...x,received:(+x.received||0)+ +q[x.id]}:x);
    const txs=got.filter(x=>x.partId).map(x=>({id:uid(),date:today(),partId:x.partId,type:'Receipt',qty:+q[x.id],location:'MAIN',poId:po.id,ref:`PO #${po.number}`,reason:'',unitCost:+x.unitCost||0}));
    const all=items.every(x=>(+x.received||0)>=(+x.qty||0)),np={...po,items,status:all?'Received':'Partially Received',receivedDate:all?today():po.receivedDate};
    update({purchaseOrders:data.purchaseOrders.some(o=>o.id===po.id)?data.purchaseOrders.map(o=>o.id===po.id?np:o):[np,...data.purchaseOrders],invTx:[...txs,...data.invTx],...log(`Received items on PO #${po.number}`)});setPo(np);setQ({})};
  return <section className="card chartCard"><h2>Receive items</h2><table><thead><tr><th>Item</th><th>Ordered</th><th>Received</th><th>Remaining</th><th>Receive now</th></tr></thead><tbody>
    {po.items.filter(x=>(+x.qty||0)>0).map(x=>{const rem=Math.max(0,(+x.qty||0)-(+x.received||0));return <tr key={x.id}><td>{x.description||'—'}{!x.partId&&<small>Free text: not added to stock</small>}</td><td>{x.qty}</td><td>{+x.received||0}</td><td>{rem}</td><td style={{width:130}}><input type="number" min="0" max={rem} value={q[x.id]||''} onChange={e=>setQ({...q,[x.id]:e.target.value})}/></td></tr>})}</tbody></table>
    <div className="adds"><button className="orange" onClick={go}>Receive into stock</button></div></section>;
}
function InventoryPage({data,update,log,trashIt,ask,clearAsk,startPO,openPM,openWO,req,clearReq}){
  const[bomPid,setBomPid]=useState('');
  const[tab,setTabRaw]=useState(NAV.restore?NAV.inv:'stock'),setTab=t=>{NAV.inv=t;setTabRaw(t)},tabs=[['stock','Stock'],['parts','Parts'],['house','House Parts'],['bom','BOMs'],['sup','Vendors'],['tx','Transactions']],sh={data,update,log,trashIt,ask,clearAsk,startPO,openPM};
  useEffect(()=>{if(ask){const m={part:'parts',supplier:'sup',reserve:'stock',tx:'stock'};if(m[ask.type])setTab(m[ask.type])}},[ask]);
  useEffect(()=>{if(req){setTab(req.tab||'parts')}},[req]);
  return <main><div className="bar"><div><p>INVENTORY & ENGINEERING</p><h1>{tabs.find(t=>t[0]===tab)[1]}</h1></div></div>
    <div className="tabs">{tabs.map(([k,l])=><button key={k} className={tab===k?'active':''} onClick={()=>setTab(k)}>{l}</button>)}</div>
    {tab==='stock'&&<StockTab {...sh}/>}{tab==='parts'&&<PartsTab {...sh} req={req} clearReq={clearReq}/>}{tab==='house'&&<HousePartsTab {...sh} openWO={openWO} goBom={id=>{setBomPid(id);setTab('bom')}}/>}{tab==='bom'&&<BOMsTab {...sh} bomPid={bomPid}/>}{tab==='sup'&&<VendorsTab {...sh}/>}{tab==='tx'&&<TxTab data={data}/>}</main>;
}
const blankSup=()=>({id:nid(),code:'',name:'',contact:'',email:'',phone:'',address:'',terms:'Net 30',leadDays:'',approved:true,quality:'',notes:''});
const DOC_KINDS=['Drawing','Specification','Work instruction','Setup sheet','Inspection report','Photo','Other'];
function PartFiles({data,partId,update,log}){
  const p=data.parts.find(x=>x.id===partId),files=(p&&p.files)||[],[kind,setKind]=useState(DOC_KINDS[0]);
  if(!p)return null;
  const setFiles=(fl,msg)=>update({parts:data.parts.map(x=>x.id===partId?{...x,files:fl}:x),...log(msg)});
  const add=async()=>{if(!api.fileAdd){hpfAlert('Adding files works in the desktop app.');return}
    try{const got=await api.fileAdd({pid:partId,scope:'part'});if(got&&got.length)setFiles([...got.map(g=>({...g,kind,by:CURRENT_USER?CURRENT_USER.name:''})),...files],`Added ${got.length} document${got.length===1?'':'s'} to part ${p.number}`)}catch(e){hpfAlert('Could not add the file(s).')}};
  const open=async f=>{const r=await api.fileOpen({rel:f.rel});if(r==='missing')hpfAlert('That file is no longer in the data folder.');else if(r&&r!=='ok')hpfAlert('Could not open the file: '+r)};
  const del=async f=>{if(!hpfConfirm(`Remove "${f.name}" from this part? The stored copy is deleted from the data folder.`))return;try{await api.fileDelete({rel:f.rel})}catch{}setFiles(files.filter(x=>x.id!==f.id),`Removed document ${f.name} from part ${p.number}`)};
  return <section className="card chartCard"><div className="bar"><h2>Documentation</h2><div className="actions"><select style={{width:190}} value={kind} onChange={e=>setKind(e.target.value)} aria-label="Document type">{DOC_KINDS.map(k=><option key={k}>{k}</option>)}</select><button className="orange" onClick={add}>Upload documents</button></div></div>
    <p className="caption">Drawings (PDF, DWG, DXF), specs, work instructions, setup sheets, inspection reports, photos, Word, Excel, text and STEP files. Pick the document type first, then upload.</p>
    {files.length>0&&<table><thead><tr><th>Document</th><th>Type</th><th>Format</th><th>Size</th><th>Added</th><th></th></tr></thead><tbody>{files.map(f=><tr key={f.id}><td><b>{f.name}</b></td><td>{f.kind||'Other'}</td><td>{(f.ext||'').toUpperCase()}</td><td>{fmtSize(f.size)}</td><td>{new Date(f.addedAt).toLocaleDateString()}{f.by?` · ${f.by}`:''}</td><td><button className="text" onClick={()=>open(f)}>Open</button><button className="text" onClick={()=>api.fileShow({rel:f.rel})}>Show in folder</button><button className="text danger" onClick={()=>del(f)}>Remove</button></td></tr>)}</tbody></table>}
    {!files.length&&<div className="empty">No documents yet. Upload the drawing, spec and work instructions for this part.</div>}</section>;
}
function HousePartsTab({data,update,log,openWO,goBom}){
  const{parts,boms,workOrders}=data,[q,setQ]=useState(''),S=stockOf(data),[mq,setMq]=useState({});
  const list=parts.filter(x=>x.make==='House'&&x.active!==false&&(x.number+x.desc).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.number.localeCompare(b.number));
  const setPart=(id,patch)=>update({parts:parts.map(x=>x.id===id?{...x,...patch}:x)});
  const makeMore=pt=>{const n=+mq[pt.id];if(!(n>0)){hpfAlert('Enter how many to make.');return}const wo=makeWO(data,pt,n,'');update({workOrders:[wo,...workOrders],...log(`Created work order #${wo.number} to make ${n} × ${pt.number}`)});setMq({...mq,[pt.id]:''});hpfAlert(`Work order #${wo.number} was created. Complete it to add the parts to stock.`)};
  return <><div className="bar"><input placeholder="Search house parts" value={q} onChange={e=>setQ(e.target.value)}/><p className="caption" style={{margin:0}}>Every part with type House gets its own folder: documents, work instructions, bill of materials, stock and work orders.</p></div>
    {list.map(x=>{const bom=boms.find(b=>b.partId===x.id),was=workOrders.filter(w=>w.makePart&&w.makePart.partId===x.id),st=S[x.id],nf=(x.files||[]).length;
      return <Fold key={x.id} head={<><b>{x.number}</b><span>{x.desc} · {nf} document{nf===1?'':'s'} · {st.onHand} on hand · {was.length} work order{was.length===1?'':'s'}</span></>}>
        <div className="hfolder">
          <section className="metrics"><Metric value={x.rev||'—'} label="Revision"/><Metric value={st.onHand} label={`On hand (${st.avail} available)`}/><Metric value={money(rollCost(data,x.id))} label="Cost to make (BOM roll-up)"/><Metric value={x.leadDays?`${x.leadDays} d`:'—'} label="Lead time"/></section>
          <PartFiles data={data} partId={x.id} update={update} log={log}/>
          <section className="card chartCard"><h2>Work instructions & notes</h2><Cell as="textarea" placeholder="Steps, setup notes, tooling, inspection points… (saved when you click away)" style={{minHeight:110}} value={x.instructions||''} onCommit={v=>setPart(x.id,{instructions:v})}/></section>
          <section className="panel chartCard"><div className="bar"><h2>Bill of materials</h2><button onClick={()=>goBom(x.id)}>{bom?'Open in BOMs':'Create the BOM'}</button></div>
            {bom&&bom.lines.length>0?<table><thead><tr><th>Component</th><th>Qty per</th><th>Scrap %</th><th>On hand</th></tr></thead><tbody>{bom.lines.map(l=>{const c=parts.find(y=>y.id===l.partId);return <tr key={l.id}><td>{c?`${c.number} — ${c.desc}`:'(deleted part)'}</td><td>{l.qty}</td><td>{l.scrap||0}</td><td>{c?S[c.id].onHand:'—'}</td></tr>})}</tbody></table>:<div className="empty">No bill of materials yet.</div>}</section>
          <section className="panel chartCard"><div className="bar"><h2>Work orders for this part</h2><div className="actions"><input type="number" min="1" placeholder="Qty to make" style={{width:120}} value={mq[x.id]||''} onChange={e=>setMq({...mq,[x.id]:e.target.value})}/><button className="orange" onClick={()=>makeMore(x)}>Make more</button></div></div>
            {was.length>0?<table><thead><tr><th>Work order</th><th>Quantity</th><th>Scheduled</th><th>Status</th><th></th></tr></thead><tbody>{was.map(w=><tr key={w.id}><td><b>#{w.number}</b></td><td>{w.makePart.qty}</td><td>{fd(w.scheduled)||'—'}</td><td>{w.status}{w.makePart.received?' · in stock':''}</td><td><button className="text" onClick={()=>openWO(w)}>Open</button></td></tr>)}</tbody></table>:<div className="empty">No work orders yet.</div>}</section>
        </div></Fold>})}
    {!list.length&&<div className="empty">{q?'No matches.':'No house parts yet. Set a part\'s type to House (Parts tab) and it gets its own folder here.'}</div>}</>;
}
function VendorsTab({data,update,log,trashIt,ask,clearAsk,startPO,openPM}){
  const{suppliers:list,parts}=data,[q,setQ]=useState(''),[draft,setDraft]=useState(null),[viewId,setViewId]=useState(null);
  useEffect(()=>{if(ask&&ask.type==='supplier'){setDraft(blankSup());setViewId(null);clearAsk()}},[ask]);
  const f=k=>e=>setDraft({...draft,[k]:e.target.type==='checkbox'?e.target.checked:e.target.value});
  const vd=v=>{const pos=data.purchaseOrders.filter(o=>o.supplierId===v.id||vendorKey(o.vendor.name)===vendorKey(v.name)),ids=new Set(pos.map(o=>o.id)),exps=data.expenses.filter(e=>ids.has(e.poId)||vendorKey(e.vendor)===vendorKey(v.name));
    const poPaid=o=>data.expenses.filter(e=>e.poId===o.id).reduce((a,e)=>a+(+e.amount||0),0),live=pos.filter(o=>o.status!=='Cancelled');
    const rec=pos.filter(o=>['Received','Closed'].includes(o.status)&&o.receivedDate&&o.delivery),ok=rec.filter(o=>o.receivedDate<=o.delivery).length;
    return{pos,exps,poPaid,ordered:live.reduce((a,o)=>a+poTotal(o),0),paid:exps.reduce((a,e)=>a+(+e.amount||0),0),owed:live.reduce((a,o)=>a+Math.max(0,poTotal(o)-poPaid(o)),0),ot:rec.length?Math.round(ok/rec.length*100):null}};
  const save=()=>{const nm=(draft.name||draft.contact||'').trim();if(!nm)return;if(list.some(x=>x.id!==draft.id&&vendorKey(x.name)===vendorKey(nm))){hpfAlert('A vendor with that name already exists.');return}
    const c={...draft,name:nm},old=list.find(x=>x.id===c.id),p={suppliers:old?list.map(x=>x.id===c.id?c:x):[c,...list],...log(`${old?'Updated':'Added'} vendor ${nm}`)};
    if(old&&vendorKey(old.name)!==vendorKey(nm)){p.purchaseOrders=data.purchaseOrders.map(o=>vendorKey(o.vendor.name)===vendorKey(old.name)?{...o,vendor:{...o.vendor,name:nm}}:o);p.expenses=data.expenses.map(e=>vendorKey(e.vendor)===vendorKey(old.name)?{...e,vendor:nm}:e)}
    update(p);setDraft(null)};
  const remove=v=>{if(hpfConfirm(`Delete vendor ${v.name}? Their purchase orders and payments stay.`)){update({suppliers:list.filter(x=>x.id!==v.id),...trashIt('supplier',v,`Vendor ${v.name}`),...log(`Deleted vendor ${v.name}`)});setViewId(null)}};
  const v=list.find(x=>x.id===viewId);
  if(draft)return <><div className="bar"><h2>{list.some(x=>x.id===draft.id)?'Edit vendor':'New vendor'}</h2><div className="actions"><button onClick={()=>setDraft(null)}>Cancel</button><button className="orange" onClick={save}>Save vendor</button></div></div>
    <section className="card"><div className="twos"><Field label="Company name"><input value={draft.name} onChange={f('name')} autoFocus/></Field><Field label="Contact name"><input value={draft.contact||''} onChange={f('contact')}/></Field></div><div className="form4"><Field label="Vendor code"><input value={draft.code} onChange={f('code')}/></Field><Field label="Email"><input value={draft.email} onChange={f('email')}/></Field><Field label="Phone"><input value={draft.phone} onChange={f('phone')}/></Field><Field label="Payment terms"><input value={draft.terms} onChange={f('terms')}/></Field></div>
      <div className="form4"><Field label="Address"><input value={draft.address} onChange={f('address')}/></Field><Field label="Lead time (days)"><input type="number" value={draft.leadDays} onChange={f('leadDays')}/></Field><Field label="Quality rating (1-5)"><input type="number" min="1" max="5" value={draft.quality} onChange={f('quality')}/></Field><label className="check"><input type="checkbox" checked={draft.approved} onChange={f('approved')}/>Approved vendor</label></div><Field label="Notes"><textarea value={draft.notes} onChange={f('notes')}/></Field></section></>;
  if(v){const d=vd(v),mine=parts.filter(x=>x.supplierId===v.id);return <><div className="bar"><div><p>VENDOR</p><h2>{v.name}</h2></div><div className="actions"><button onClick={()=>setViewId(null)}>← All vendors</button><button onClick={()=>setDraft(v)}>Edit</button><button className="orange" onClick={()=>startPO(v)}>+ Purchase order</button></div></div>
    <section className="metrics"><Metric value={money(d.ordered)} label="Total ordered"/><Metric value={money(d.paid)} label="Total paid"/><Metric value={money(d.owed)} label="Balance owed"/><Metric value={d.ot==null?'—':d.ot+'%'} label="On-time delivery"/></section>
    <section className="card"><p><b>{v.contact?`Contact: ${v.contact}`:'No contact name'}</b>{v.code?`  ·  Code ${v.code}`:''}</p><p>{[v.phone,v.email].filter(Boolean).join(' · ')||'No phone or email on file'}</p><p style={{whiteSpace:'pre-line'}}>{v.address}</p><p className="caption">{[v.terms&&`Terms: ${v.terms}`,v.leadDays&&`Lead time ${v.leadDays} days`,v.quality&&`Quality ${v.quality}/5`,v.approved?'Approved vendor':'Not approved'].filter(Boolean).join(' · ')}</p>{v.notes&&<p className="caption">{v.notes}</p>}</section>
    <section className="panel chartCard"><h2>Purchase orders</h2><table><thead><tr><th>PO</th><th>Project</th><th>Date</th><th>Status</th><th>Total</th><th>Paid</th><th>Balance</th><th></th></tr></thead><tbody>{d.pos.map(o=>{const t=poTotal(o),pd=d.poPaid(o);return <tr key={o.id} className={t-pd>0.005&&o.status!=='Cancelled'?'owed':''}><td><b>#{o.number}</b></td><td>{data.projects.find(x=>x.id===o.projectId)?.name||'—'}</td><td>{fd(o.date)}</td><td>{o.status}</td><td>{money(t)}</td><td>{money(pd)}</td><td>{t-pd>0.005&&o.status!=='Cancelled'?<b className="balance">{money(t-pd)}</b>:'—'}</td><td><button className="text" onClick={()=>openPM('po',o.id)}>Open</button></td></tr>})}</tbody></table>{!d.pos.length&&<div className="empty">No purchase orders for this vendor yet.</div>}</section>
    <section className="panel chartCard"><h2>Payments and expenses</h2><table><thead><tr><th>Date</th><th>Description</th><th>Category</th><th>Amount</th></tr></thead><tbody>{d.exps.map(e=><tr key={e.id}><td>{fd(e.date)}</td><td>{e.description||'—'}</td><td>{e.category}</td><td>{money(e.amount)}</td></tr>)}</tbody></table>{!d.exps.length&&<div className="empty">Nothing paid to this vendor yet.</div>}</section>
    {mine.length>0&&<section className="panel chartCard"><h2>Parts this vendor supplies</h2><table><thead><tr><th>Part</th><th>Description</th><th>Standard cost</th></tr></thead><tbody>{mine.map(x=><tr key={x.id}><td><b>{x.number}</b></td><td>{x.desc}</td><td>{x.stdCost!==''?money(x.stdCost):'—'}</td></tr>)}</tbody></table></section>}</>}
  const rows=list.filter(x=>(x.name+(x.contact||'')+x.code+x.phone+x.email+x.address).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.name.localeCompare(b.name));
  return <><div className="bar"><input placeholder="Search company, contact, phone, email" value={q} onChange={e=>setQ(e.target.value)}/></div>
    <section className="panel"><table><thead><tr><th>Vendor / company</th><th>Contact</th><th>Terms</th><th>Purchase orders</th><th>Ordered</th><th>Balance owed</th><th>On-time</th><th></th></tr></thead><tbody>{rows.map(x=>{const d=vd(x);return <tr key={x.id} className={d.owed>0.005?'owed':''}><td><b>{x.name}</b>{x.code&&<small>{x.code}</small>}</td><td>{x.contact||'—'}<small>{[x.phone,x.email].filter(Boolean).join(' · ')}</small></td><td>{x.terms||'—'}</td><td>{d.pos.length}</td><td>{money(d.ordered)}</td><td>{d.owed>0.005?<b className="balance">{money(d.owed)}</b>:'—'}</td><td>{d.ot==null?'—':d.ot+'%'}</td><td><button className="text" onClick={()=>setViewId(x.id)}>View</button><button className="text" onClick={()=>setDraft(x)}>Edit</button><button className="text danger" onClick={()=>remove(x)}>Delete</button></td></tr>})}</tbody></table>{!rows.length&&<div className="empty">No vendors yet. Use + Vendor in the left column, or save a purchase order or an expense and the vendor is added for you.</div>}</section></>;
}
const parseType=v=>/^(house|make|made|in-?house)$/i.test((v||'').trim())?'House':/^outsource/i.test((v||'').trim())?'Outsource':'Buy';
const blankPart=()=>({id:nid(),number:'',desc:'',category:'',rev:'A',uom:'ea',make:'Buy',active:true,stdCost:'',leadDays:'',supplierId:'',reorderPoint:'',safetyStock:'',lot:false,notes:''});
function PartsTab({data,update,log,trashIt,ask,clearAsk,req,clearReq}){
  const{parts,suppliers,boms}=data,[q,setQ]=useState(''),[d,setD]=useState(null),[wu,setWu]=useState(null),[msg,setMsg]=useState('');
  const f=k=>e=>setD({...d,[k]:e.target.type==='checkbox'?e.target.checked:e.target.value});
  useEffect(()=>{if(ask&&ask.type==='part'){setD(blankPart());clearAsk()}},[ask]);
  useEffect(()=>{if(req&&req.open){const p=parts.find(x=>x.id===req.open);if(p){setD(p);clearReq()}}},[req,parts]);
  const save=()=>{if(!d.number.trim())return;if(parts.some(x=>x.id!==d.id&&x.number.toLowerCase()===d.number.trim().toLowerCase())){hpfAlert('A part with that number already exists.');return}const ex=parts.some(x=>x.id===d.id);update({parts:ex?parts.map(x=>x.id===d.id?{...d,number:d.number.trim()}:x):[{...d,number:d.number.trim()},...parts],...log(`${ex?'Updated':'Added'} part ${d.number}`)});setD(null)};
  const remove=x=>{if(hpfConfirm(`Delete part ${x.number}?`))update({parts:parts.filter(y=>y.id!==x.id),...trashIt('part',x,`Part ${x.number}`),...log(`Deleted part ${x.number}`)})};
  const importCsv=async e=>{const fl=e.target.files[0];if(!fl)return;const rows=csvObjects(await readText(fl));e.target.value='';let added=0,skipped=0,list=parts;
    rows.forEach(r=>{const num=r.partnumber||r.number||r.part;if(!num||list.some(x=>x.number.toLowerCase()===num.toLowerCase())){skipped++;return}const sp=suppliers.find(x=>x.name.toLowerCase()===(r.supplier||'').toLowerCase()||(x.code&&x.code.toLowerCase()===(r.supplier||'').toLowerCase()));
      list=[{...blankPart(),number:num,desc:r.description||r.desc||'',category:r.category||'',rev:r.revision||r.rev||'A',uom:r.uom||'ea',make:parseType(r.type||r.makebuy||''),stdCost:r.standardcost||r.stdcost||r.cost||'',leadDays:r.leadtime||r.leaddays||'',reorderPoint:r.reorderpoint||'',safetyStock:r.safetystock||'',supplierId:sp?.id||''},...list];added++});
    update({parts:list,...log(`Imported ${added} parts from CSV`)});setMsg(`Imported ${added} part${added===1?'':'s'}${skipped?`, skipped ${skipped} (duplicate or missing part number)`:''}.`)};
  if(d)return <><div className="bar"><h2>{parts.some(x=>x.id===d.id)?'Edit part':'New part'}</h2><div className="actions"><button onClick={()=>setD(null)}>Cancel</button><button className="orange" onClick={save}>Save part</button></div></div>
    <section className="card"><div className="form4"><Field label="Part number"><input value={d.number} onChange={f('number')} autoFocus/></Field><Field label="Revision"><input value={d.rev} onChange={f('rev')}/></Field><Field label="Category"><input value={d.category} onChange={f('category')}/></Field><Field label="Unit of measure"><input value={d.uom} onChange={f('uom')}/></Field></div><Field label="Description"><input value={d.desc} onChange={f('desc')}/></Field>
      <div className="form4"><Field label="Part type (Buy / House / Outsource)"><select value={d.make} onChange={f('make')}><option>Buy</option><option>House</option><option>Outsource</option></select>{d.make==='House'&&<small>House part, made by the company: when more are needed a work order is created instead of a purchase order, and it gets its own folder under Inventory › House Parts.</small>}</Field><Field label="Standard cost ($)"><input type="number" step=".01" value={d.stdCost} onChange={f('stdCost')}/></Field><Field label="Lead time (days)"><input type="number" value={d.leadDays} onChange={f('leadDays')}/></Field><Field label="Preferred vendor"><select value={d.supplierId} onChange={f('supplierId')}><option value="">None</option>{suppliers.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field></div>
      <div className="form4"><Field label="Reorder point"><input type="number" value={d.reorderPoint} onChange={f('reorderPoint')}/></Field><Field label="Safety stock"><input type="number" value={d.safetyStock} onChange={f('safetyStock')}/></Field><label className="check"><input type="checkbox" checked={d.lot} onChange={f('lot')}/>Lot / serial tracked</label><label className="check"><input type="checkbox" checked={d.active} onChange={f('active')}/>Active</label></div><Field label="Notes"><textarea value={d.notes} onChange={f('notes')}/></Field></section></>;
  const rows=parts.filter(x=>(x.number+x.desc+x.category).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.number.localeCompare(b.number)),used=id=>boms.filter(b=>b.lines.some(l=>l.partId===id)).map(b=>parts.find(x=>x.id===b.partId)?.number).filter(Boolean);
  return <>{msg&&<p className="notice">{msg}</p>}<div className="bar"><input placeholder="Search part number, description, category" value={q} onChange={e=>setQ(e.target.value)}/><div className="actions"><label className="add">Import CSV<input type="file" accept=".csv,text/csv" hidden onChange={importCsv}/></label><button onClick={()=>csv('parts.csv',[['Part number','Description','Category','Revision','UOM','Type','Standard cost','Lead time','Reorder point','Safety stock','Supplier'],...parts.map(x=>[x.number,x.desc,x.category,x.rev,x.uom,x.make,x.stdCost,x.leadDays,x.reorderPoint,x.safetyStock,suppliers.find(s=>s.id===x.supplierId)?.name||''])])}>Export CSV</button></div></div>
    {wu&&<p className="notice">Where used: <b>{wu.number}</b> is in {used(wu.id).length?used(wu.id).join(', '):'no BOMs'}. <button className="text" onClick={()=>setWu(null)}>Hide</button></p>}
    <section className="panel"><table><thead><tr><th>Part</th><th>Category</th><th>Rev</th><th>Type</th><th>Std cost</th><th>Lead time</th><th>Vendor</th><th></th></tr></thead><tbody>{rows.map(x=><tr key={x.id} className={x.active===false?'':''}><td><b>{x.number}</b><small>{x.desc}</small></td><td>{x.category||'—'}</td><td>{x.rev}</td><td>{x.make}</td><td>{x.stdCost!==''?money(x.stdCost):'—'}</td><td>{x.leadDays?`${x.leadDays} d`:'—'}</td><td>{suppliers.find(s=>s.id===x.supplierId)?.name||'—'}</td><td><button className="text" onClick={()=>setD(x)}>Edit</button><button className="text" onClick={()=>setWu(x)}>Where used</button><button className="text danger" onClick={()=>remove(x)}>Delete</button></td></tr>)}</tbody></table>{!rows.length&&<div className="empty">No parts yet. Add one, or import a CSV with columns: part number, description, category, revision, uom, type, standard cost, lead time, reorder point, safety stock, supplier.</div>}</section></>;
}
function BOMsTab({data,update,log,bomPid}){
  const{parts,boms}=data,[pid,setPid]=useState(bomPid||''),[bq,setBq]=useState(1),[cmp,setCmp]=useState(''),[msg,setMsg]=useState(''),part=parts.find(x=>x.id===pid),bom=boms.find(b=>b.partId===pid),S=stockOf(data);
  const saveBom=nb=>update({boms:boms.some(b=>b.id===nb.id)?boms.map(b=>b.id===nb.id?nb:b):[nb,...boms]});
  const create=()=>saveBom({id:nid(),partId:pid,rev:part.rev||'A',effective:today(),lines:[],revs:[]});
  const line=(i,k,v)=>saveBom({...bom,lines:bom.lines.map((l,n)=>n===i?{...l,[k]:v}:l)});
  const release=()=>{if(hpfConfirm(`Release a new revision? Revision ${bom.rev} is saved in the history.`))saveBom({...bom,revs:[{rev:bom.rev,date:today(),lines:bom.lines},...bom.revs],rev:nextRev(bom.rev),effective:today()})};
  const copyTo=id=>{if(!id)return;if(boms.some(b=>b.partId===id)&&!hpfConfirm('That part already has a BOM. Replace its lines?'))return;const nb={id:boms.find(b=>b.partId===id)?.id||nid(),partId:id,rev:parts.find(x=>x.id===id)?.rev||'A',effective:today(),lines:bom.lines.map(l=>({...l,id:nid()})),revs:[]};update({boms:boms.some(b=>b.partId===id)?boms.map(b=>b.partId===id?nb:b):[nb,...boms],...log(`Copied BOM ${part.number} to ${parts.find(x=>x.id===id).number}`)});setMsg('BOM copied.')};
  const importBom=async e=>{const fl=e.target.files[0];if(!fl)return;const rows=csvObjects(await readText(fl));e.target.value='';let nbs=[...boms],n=0,miss=[];
    const byParent={};rows.forEach(r=>{const par=parts.find(x=>x.number.toLowerCase()===(r.parent||r.assembly||'').toLowerCase()),com=parts.find(x=>x.number.toLowerCase()===(r.component||r.child||'').toLowerCase());if(!par||!com){miss.push(r.parent+'/'+r.component);return}(byParent[par.id]=byParent[par.id]||[]).push({id:nid(),partId:com.id,qty:r.qty||r.quantity||1,scrap:r.scrap||0,ref:r.reference||r.ref||'',note:''});n++});
    Object.entries(byParent).forEach(([id,lines])=>{const ex=nbs.find(b=>b.partId===id);nbs=ex?nbs.map(b=>b.partId===id?{...b,lines}:b):[{id:nid(),partId:id,rev:parts.find(x=>x.id===id).rev||'A',effective:today(),lines,revs:[]},...nbs]});
    update({boms:nbs,...log(`Imported ${n} BOM lines from CSV`)});setMsg(`Imported ${n} BOM line${n===1?'':'s'}${miss.length?`; ${miss.length} skipped because a part number was not found`:''}. Columns: parent, component, qty, scrap, reference.`)};
  const D=data,ex=part&&bom?explode(D,pid,+bq||0):[];const need={};ex.filter(x=>!x.sub).forEach(x=>{need[x.partId]=(need[x.partId]||0)+x.need});
  const short=Object.entries(need).map(([id,n])=>({p:parts.find(x=>x.id===id),need:n,avail:S[id]?.avail||0})).filter(r=>r.p).map(r=>({...r,short:Math.max(0,r.need-r.avail)}));
  const old=bom?.revs.find(r=>r.rev===cmp),diff=old?(()=>{const am=Object.fromEntries(old.lines.map(l=>[l.partId,l])),bm=Object.fromEntries(bom.lines.map(l=>[l.partId,l]));return[...bom.lines.filter(l=>!am[l.partId]).map(l=>['Added',l,null]),...old.lines.filter(l=>!bm[l.partId]).map(l=>['Removed',l,null]),...bom.lines.filter(l=>am[l.partId]&&(+am[l.partId].qty!==+l.qty||+am[l.partId].scrap!==+l.scrap)).map(l=>['Changed',l,am[l.partId]])]})():[];
  const pn=id=>{const x=parts.find(y=>y.id===id);return x?`${x.number} — ${x.desc}`:'(deleted part)'};
  return <>{msg&&<p className="notice">{msg}</p>}<div className="bar"><div style={{width:360}}><Field label="Assembly / parent part"><select value={pid} onChange={e=>{setPid(e.target.value);setCmp('');setMsg('')}}><option value="">Choose a part…</option>{parts.map(x=>{const b=boms.find(y=>y.partId===x.id);return <option key={x.id} value={x.id}>{x.number} — {x.desc}{b?' (has BOM)':''}</option>})}</select></Field></div><div className="actions"><label className="add">Import BOM CSV<input type="file" accept=".csv,text/csv" hidden onChange={importBom}/></label></div></div>
    {!part?<p className="caption">Pick a part to view or build its bill of materials. Sub-assemblies roll up automatically.</p>:!bom?<div className="adds"><button className="orange" onClick={create}>Create BOM for {part.number}</button></div>:<>
      <section className="metrics"><Metric value={`Rev ${bom.rev}`} label={`Effective ${fd(bom.effective)}`}/><Metric value={money(rollCost(D,pid))} label="Rolled-up unit cost"/><Metric value={bom.lines.length} label="Component lines"/></section>
      <section className="card"><h2>Components</h2><table className="items"><thead><tr><th>Component part</th><th>Qty per</th><th>Scrap %</th><th>Reference</th><th>Note</th><th></th></tr></thead><tbody>{bom.lines.map((l,i)=><tr key={l.id}><td><select value={l.partId} onChange={e=>line(i,'partId',e.target.value)}>{parts.filter(x=>x.id!==pid).map(x=><option key={x.id} value={x.id}>{x.number} — {x.desc}</option>)}</select></td><td><Cell type="number" step="any" value={l.qty} onCommit={v=>line(i,'qty',v)}/></td><td><Cell type="number" step="any" value={l.scrap} onCommit={v=>line(i,'scrap',v)}/></td><td><Cell value={l.ref} onCommit={v=>line(i,'ref',v)}/></td><td><Cell value={l.note} onCommit={v=>line(i,'note',v)}/></td><td><button className="remove" onClick={()=>saveBom({...bom,lines:bom.lines.filter((_,n)=>n!==i)})}>×</button></td></tr>)}</tbody></table>
        <div className="adds"><button onClick={()=>{const c=parts.find(x=>x.id!==pid);if(c)saveBom({...bom,lines:[...bom.lines,{id:nid(),partId:c.id,qty:1,scrap:0,ref:'',note:''}]})}}>+ Component</button><button onClick={release}>Release new revision</button><select style={{width:220}} value="" onChange={e=>{copyTo(e.target.value);e.target.value=''}}><option value="">Copy this BOM to…</option>{parts.filter(x=>x.id!==pid).map(x=><option key={x.id} value={x.id}>{x.number}</option>)}</select></div></section>
      {bom.revs.length>0&&<section className="card chartCard"><h2>Revision history</h2><Field label="Compare current revision with"><select value={cmp} onChange={e=>setCmp(e.target.value)}><option value="">Choose a revision…</option>{bom.revs.map(r=><option key={r.rev} value={r.rev}>Rev {r.rev} ({fd(r.date)})</option>)}</select></Field>
        {old&&<table><thead><tr><th>Change</th><th>Component</th><th>Qty</th><th>Scrap %</th></tr></thead><tbody>{diff.map(([k,l,o],i)=><tr key={i}><td><b>{k}</b></td><td>{pn(l.partId)}</td><td>{o?`${o.qty} → ${l.qty}`:l.qty}</td><td>{o?`${o.scrap||0} → ${l.scrap||0}`:l.scrap||0}</td></tr>)}</tbody></table>}{old&&!diff.length&&<div className="empty">No differences.</div>}</section>}
      <section className="panel chartCard"><div className="bar"><h2>Explosion & shortages</h2><div style={{width:160}}><Field label="Build quantity"><input type="number" min="1" value={bq} onChange={e=>setBq(e.target.value)}/></Field></div></div>
        <table><thead><tr><th>Level</th><th>Part</th><th>Reference</th><th>Required</th></tr></thead><tbody>{ex.map((x,i)=><tr key={i}><td>{'›'.repeat(x.level)}</td><td style={{paddingLeft:8+x.level*14}}>{pn(x.partId)}{x.sub&&<small>Sub-assembly</small>}</td><td>{x.ref||'—'}</td><td>{+x.need.toFixed(3)}</td></tr>)}</tbody></table>
        <h3 style={{margin:'16px 12px 6px'}}>Purchased / raw parts needed vs. available</h3><table><thead><tr><th>Part</th><th>Required</th><th>Available</th><th>Short</th></tr></thead><tbody>{short.map(r=><tr key={r.p.id} className={r.short>0?'owed':''}><td>{r.p.number}<small>{r.p.desc}</small></td><td>{+r.need.toFixed(3)}</td><td>{r.avail}</td><td>{r.short>0?<b className="balance">{+r.short.toFixed(3)}</b>:'—'}</td></tr>)}</tbody></table>
        {short.some(r=>r.short>0)&&<div className="adds"><button className="orange" onClick={()=>poFromShortages(data,update,log,short.filter(r=>r.short>0).map(r=>({p:r.p,qty:Math.ceil(r.short)})))}>Create purchase orders / work orders for shortages</button></div>}</section></>}</>;
}
function TxForm({data,update,log,preset,onDone}){
  const{parts,projects,workOrders}=data,S=stockOf(data),[f,setF]=useState({partId:preset?.partId||parts[0]?.id||'',type:preset?.type||'Receipt',qty:'',loc:'MAIN',to:'',ref:'',reason:'',cost:''}),set=k=>e=>setF({...f,[k]:e.target.value}),p=parts.find(x=>x.id===f.partId),s=S[f.partId]||{locs:{}};
  const go=()=>{
    const q=+f.qty;if(!p||!q){hpfAlert('Choose a part and enter a quantity.');return}
    if(f.type!=='Adjustment'&&q<0){hpfAlert('Enter a positive quantity.');return}
    if(f.type==='Adjustment'&&!f.reason.trim()){hpfAlert('An adjustment needs a reason.');return}
    const loc=(f.loc||'MAIN').trim().toUpperCase(),here=s.locs[loc]||0;
    if((f.type==='Issue'||f.type==='Transfer'||(f.type==='Adjustment'&&q<0))&&Math.abs(q)>here){hpfAlert(`Only ${here} on hand at ${loc}.`);return}
    if(f.type==='Transfer'&&!f.to.trim()){hpfAlert('Enter the destination location.');return}
    const base={id:uid(),date:today(),partId:p.id,location:loc,ref:f.ref,reason:f.reason,unitCost:+f.cost||(f.type==='Receipt'?+p.stdCost||0:0)};
    const txs=f.type==='Transfer'?[{...base,type:'Transfer',qty:-q},{...base,id:uid(),type:'Transfer',qty:q,location:f.to.trim().toUpperCase()}]:[{...base,type:f.type,qty:f.type==='Issue'?-q:q}];
    update({invTx:[...txs,...data.invTx],...log(`${f.type} ${q} × ${p.number}`)});onDone()};
  return <section className="card"><h2>Inventory transaction</h2><div className="form4"><Field label="Part"><select value={f.partId} onChange={set('partId')}>{parts.map(x=><option key={x.id} value={x.id}>{x.number} — {x.desc}</option>)}</select></Field><Field label="Type"><select value={f.type} onChange={set('type')}>{['Receipt','Issue','Return','Adjustment','Transfer'].map(x=><option key={x}>{x}</option>)}</select></Field><Field label={f.type==='Adjustment'?'Quantity (+ or −)':'Quantity'}><input type="number" step="any" value={f.qty} onChange={set('qty')}/></Field><Field label="Location / bin"><input value={f.loc} onChange={set('loc')}/></Field></div>
    <div className="form4">{f.type==='Transfer'&&<Field label="To location"><input value={f.to} onChange={set('to')}/></Field>}{f.type==='Receipt'&&<Field label="Unit cost ($)"><input type="number" step=".01" placeholder={p?.stdCost?`${money(p.stdCost)} standard`:''} value={f.cost} onChange={set('cost')}/></Field>}<Field label="Reference (project or work order)"><select value={f.ref} onChange={set('ref')}><option value="">None</option>{projects.map(x=><option key={x.id} value={'Project: '+x.name}>Project: {x.name}</option>)}{workOrders.map(x=><option key={x.id} value={'WO #'+x.number}>WO #{x.number} {x.customer.name}</option>)}</select></Field><Field label={f.type==='Adjustment'?'Reason (required)':'Note'}><input value={f.reason} onChange={set('reason')}/></Field></div>
    <p className="caption">{p?`On hand: ${Object.entries(s.locs).filter(([,v])=>v).map(([k,v])=>`${k} ${v}`).join(' · ')||'none'}`:''}</p><div className="actions"><button onClick={onDone}>Cancel</button><button className="orange" onClick={go}>Post transaction</button></div></section>;
}
function StockTab({data,update,log,ask,clearAsk}){
  const{parts,projects,reservations}=data,S=stockOf(data),[q,setQ]=useState(''),[tx,setTx]=useState(null),[rv,setRv]=useState({partId:'',qty:'',projectId:''}),[rsvOpen,setRsvOpen]=useState(false),[mk,setMk]=useState(null);
  const act=parts.filter(x=>x.active!==false),rows=act.filter(x=>(x.number+x.desc).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>a.number.localeCompare(b.number));
  const sug=act.map(x=>{const s=S[x.id],rp=+x.reorderPoint||0,have=s.avail+s.onOrder;return rp>0&&have<rp?{p:x,qty:Math.ceil(rp+(+x.safetyStock||0)-have)}:null}).filter(Boolean);
  const short=act.filter(x=>S[x.id].avail<0),isSug=id=>sug.some(x=>x.p.id===id);
  useEffect(()=>{if(!ask)return;if(ask.type==='tx'||ask.type==='reserve'){if(!parts.length)hpfAlert('Add a part first (Inventory › Parts).');else if(ask.type==='tx')setTx({});else setRsvOpen(true);clearAsk()}},[ask]);
  const reserve=()=>{const s=S[rv.partId],n=+rv.qty;if(!rv.partId||!(n>0)){hpfAlert('Choose a part and quantity.');return}if(n>s.avail){hpfAlert(`Only ${s.avail} available.`);return}update({reservations:[{id:uid(),partId:rv.partId,qty:n,projectId:rv.projectId,date:today(),status:'Open'},...reservations],...log(`Reserved ${n} × ${parts.find(x=>x.id===rv.partId).number}`)});setRv({...rv,qty:''});setRsvOpen(false)};
  if(tx)return <TxForm data={data} update={update} log={log} preset={tx} onDone={()=>setTx(null)}/>;
  if(rsvOpen)return <section className="card"><h2>Reserve a part</h2><div className="form4"><Field label="Part"><select value={rv.partId} onChange={e=>setRv({...rv,partId:e.target.value})}><option value="">Choose…</option>{act.map(x=><option key={x.id} value={x.id}>{x.number} — {x.desc} ({S[x.id].avail} available)</option>)}</select></Field><Field label="Quantity"><input type="number" value={rv.qty} onChange={e=>setRv({...rv,qty:e.target.value})}/></Field><Field label="For project"><select value={rv.projectId} onChange={e=>setRv({...rv,projectId:e.target.value})}><option value="">None</option>{projects.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field></div><div className="actions"><button onClick={()=>setRsvOpen(false)}>Cancel</button><button className="orange" onClick={reserve}>Reserve</button></div></section>;
  if(mk)return <section className="card"><h2>Make parts in-house</h2><p className="caption">Creates a work order for the shop to build these parts. When the work order is completed, the finished parts are added to stock.</p><div className="form4"><Field label="Part"><select value={mk.partId} onChange={e=>setMk({...mk,partId:e.target.value})}>{parts.filter(x=>x.make==='House').map(x=><option key={x.id} value={x.id}>{x.number} — {x.desc}</option>)}</select></Field><Field label="Quantity"><input type="number" min="1" value={mk.qty} onChange={e=>setMk({...mk,qty:e.target.value})}/></Field><Field label="Needed by"><input type="date" value={mk.due} onChange={e=>setMk({...mk,due:e.target.value})}/></Field></div>
    <div className="actions"><button onClick={()=>setMk(null)}>Cancel</button><button className="orange" onClick={()=>{const pt=parts.find(x=>x.id===mk.partId),q=+mk.qty;if(!pt||!(q>0)){hpfAlert('Choose a part and enter how many to make.');return}const wo=makeWO(data,pt,q,mk.due);update({workOrders:[wo,...data.workOrders],...log(`Created work order #${wo.number} to make ${q} × ${pt.number}`)});setMk(null);hpfAlert(`Work order #${wo.number} was created. Complete it to add the parts to stock.`)}}>Create work order</button></div></section>;
  return <><section className="metrics"><Metric value={money(act.reduce((a,x)=>a+S[x.id].value,0))} label="Inventory value"/><Metric value={sug.length} label="Parts at or below reorder point"/><Metric value={short.length} label="Shortages (over-allocated)"/><Metric value={reservations.filter(r=>r.status==='Open').length} label="Open reservations"/></section>
    <div className="bar chartCard"><input placeholder="Search parts" value={q} onChange={e=>setQ(e.target.value)}/><div className="actions"><button onClick={()=>csv('stock.csv',[['Part','Description','On hand','Allocated','Available','On order','Reorder point','Avg cost','Value'],...act.map(x=>{const s=S[x.id];return[x.number,x.desc,s.onHand,s.alloc,s.avail,s.onOrder,x.reorderPoint,s.avg.toFixed(2),s.value.toFixed(2)]})])}>Export CSV</button></div></div>
    <section className="panel"><table><thead><tr><th>Part</th><th>On hand</th><th>Allocated</th><th>Available</th><th>On order</th><th>Reorder pt</th><th>Value</th><th>Status</th><th></th></tr></thead><tbody>{rows.map(x=>{const s=S[x.id],st=s.avail<0?'Shortage':isSug(x.id)?'Reorder':'OK';return <tr key={x.id} className={st==='Shortage'?'owed':''}><td><b>{x.number}</b><small>{x.desc}{Object.keys(s.locs).filter(l=>s.locs[l]).length>0?` · ${Object.entries(s.locs).filter(([,v])=>v).map(([k,v])=>`${k} ${v}`).join(', ')}`:''}</small></td><td>{s.onHand}</td><td>{s.alloc}</td><td><b>{s.avail}</b></td><td>{s.onOrder}</td><td>{x.reorderPoint||'—'}</td><td>{money(s.value)}</td><td>{st==='OK'?'OK':<span className="badge">{st}</span>}</td><td><button className="text" onClick={()=>setTx({partId:x.id,type:'Receipt'})}>Receive</button><button className="text" onClick={()=>setTx({partId:x.id,type:'Issue'})}>Issue</button><button className="text" onClick={()=>setTx({partId:x.id,type:'Adjustment'})}>Adjust</button>{x.make==='House'&&<button className="text" onClick={()=>setMk({partId:x.id,qty:'',due:''})}>Make more</button>}</td></tr>})}</tbody></table>{!rows.length&&<div className="empty">No parts yet. Add parts on the Parts tab, then receive stock here.</div>}</section>
    {sug.length>0&&<section className="panel chartCard"><h2>Reorder suggestions</h2><table><thead><tr><th>Part</th><th>Available + on order</th><th>Reorder point</th><th>Suggested order</th><th>Vendor</th><th>Action</th></tr></thead><tbody>{sug.map(r=><tr key={r.p.id}><td>{r.p.number}<small>{r.p.desc}</small></td><td>{S[r.p.id].avail+S[r.p.id].onOrder}</td><td>{r.p.reorderPoint}</td><td><b>{r.qty}</b></td><td>{r.p.make==='House'?'—':data.suppliers.find(x=>x.id===r.p.supplierId)?.name||'—'}</td><td>{r.p.make==='House'?'House part: make (work order)':'Buy (purchase order)'}</td></tr>)}</tbody></table><div className="adds"><button className="orange" onClick={()=>poFromShortages(data,update,log,sug)}>Create draft purchase orders / work orders</button></div></section>}
    <section className="card chartCard"><h2>Material reservations</h2><p className="caption">Use Reserve Part in the left column to hold stock for a project.</p>
      {reservations.filter(r=>r.status==='Open').length>0&&<table><thead><tr><th>Part</th><th>Qty</th><th>Project</th><th>Date</th><th></th></tr></thead><tbody>{reservations.filter(r=>r.status==='Open').map(r=><tr key={r.id}><td>{parts.find(x=>x.id===r.partId)?.number||'—'}</td><td>{r.qty}</td><td>{projects.find(x=>x.id===r.projectId)?.name||'—'}</td><td>{fd(r.date)}</td><td><button className="text" onClick={()=>update({reservations:reservations.map(x=>x.id===r.id?{...x,status:'Released'}:x)})}>Release</button></td></tr>)}</tbody></table>}</section></>;
}
function TxTab({data}){
  const{invTx,parts}=data,[pid,setPid]=useState(''),[ty,setTy]=useState(''),rows=invTx.filter(t=>(!pid||t.partId===pid)&&(!ty||t.type===ty)).slice(0,300),pn=id=>parts.find(x=>x.id===id)?.number||'(deleted)';
  return <><div className="bar"><div className="actions"><select style={{width:200}} value={pid} onChange={e=>setPid(e.target.value)}><option value="">All parts</option>{parts.map(x=><option key={x.id} value={x.id}>{x.number}</option>)}</select><select value={ty} onChange={e=>setTy(e.target.value)}><option value="">All types</option>{['Receipt','Issue','Return','Adjustment','Transfer'].map(x=><option key={x}>{x}</option>)}</select></div><button onClick={()=>csv('inventory-transactions.csv',[['Date','Part','Type','Quantity','Location','Reference','Reason','Unit cost'],...invTx.map(t=>[t.date,pn(t.partId),t.type,t.qty,t.location,t.ref,t.reason,t.unitCost])])}>Export CSV</button></div>
    <section className="panel"><table><thead><tr><th>Date</th><th>Part</th><th>Type</th><th>Qty</th><th>Location</th><th>Reference / reason</th><th>Unit cost</th></tr></thead><tbody>{rows.map(t=><tr key={t.id}><td>{fd(t.date)}</td><td>{pn(t.partId)}</td><td>{t.type}</td><td><b className={t.qty<0?'balance':''}>{t.qty>0?'+':''}{t.qty}</b></td><td>{t.location}</td><td>{[t.ref,t.reason].filter(Boolean).join(' · ')||'—'}</td><td>{t.unitCost?money(t.unitCost):'—'}</td></tr>)}</tbody></table>{!rows.length&&<div className="empty">No inventory transactions yet.</div>}</section></>;
}
const TASK_STATUS=['Not Started','In Progress','Blocked','Complete'],DEP_TYPES=['FS','SS','FF','SF'];
const T0=t=>/^\d\d:\d\d$/.test(t||'')?t:'08:00';
const toH=(date,time)=>dnum(okDate(date)?date:today())*24+(+T0(time).slice(0,2))+(+T0(time).slice(3,5))/60;
const fromH=h=>{const m=Math.round(h*60),d=Math.floor(m/1440),r=m-d*1440;return{date:dstr(d),time:String(Math.floor(r/60)).padStart(2,'0')+':'+String(r%60).padStart(2,'0')}};
const parseLen=(str,unit='d')=>{const m=String(str).trim().toLowerCase().match(/^(\d+(?:\.\d+)?|\.\d+)\s*(m|min|mins|minute|minutes|h|hr|hrs|hour|hours|d|day|days|w|wk|wks|week|weeks)?$/);if(!m)return null;const u=m[2]||unit;return +m[1]*(/^m/.test(u)?1/60:/^h/.test(u)?1:/^w/.test(u)?168:24)};
const fmtLen=h=>{h=+h||0;if(h<=0)return'0';if(h<1)return`${Math.round(h*60)} min`;if(h<24)return`${+h.toFixed(2)} h`;const d=Math.floor(h/24+1e-9),r=+(h-d*24).toFixed(2);return r?`${d} d ${r} h`:`${d} d`};
const DEP_LABEL={FS:'Finish → Start (starts after it finishes)',SS:'Start → Start (starts when it starts)',FF:'Finish → Finish (finishes when it finishes)',SF:'Start → Finish (finishes when it starts)'};
// A task's length (durH, in hours either way it was entered) always means the same
// amount of work. With shop hours OFF, that work is laid out as one continuous block
// starting at the task's start (unchanged from before this feature existed). With shop
// hours ON, that same amount of work is instead laid out only across the shop's open
// hours and working days — a task that needs more hours than fit in one day's window
// automatically continues on the next working day, so its calendar span can run
// longer than its raw hour count once nights, weekends and days off don't count as
// work time (this is the point of the feature: the schedule reflects when the shop is
// actually open, not a naive round-the-clock count).
const segsOf=(t,shop)=>t.segs&&t.segs.length?t.segs.map(g=>({es:toH(g.start,g.time),dur:Math.max(0,+g.dh||0)})):splitToShop(toH(t.start,t.startTime),durH(t),shop);
const shiftTask=(t,dh)=>{if(t.segs&&t.segs.length){const segs=t.segs.map(g=>{const f=fromH(toH(g.start,g.time)+dh);return{...g,start:f.date,time:f.time}});return{...t,segs,start:segs[0].start,startTime:segs[0].time}}const f=fromH(toH(t.start,t.startTime)+dh);return{...t,start:f.date,startTime:f.time}};
const resizeTask=(t,dh)=>{if(t.segs&&t.segs.length){let k=0,best=-1;t.segs.forEach((g,i)=>{const e=toH(g.start,g.time)+(+g.dh||0);if(e>best){best=e;k=i}});const segs=t.segs.map((g,i)=>i===k?{...g,dh:Math.max(0,(+g.dh||0)+dh)}:g),w=segs.reduce((a,g)=>a+(+g.dh||0),0);return{...t,segs,dh:w,days:Number((w/24).toFixed(4))}}const nd=Math.max(0,durH(t)+dh);return{...t,dh:nd,days:Number((nd/24).toFixed(4))}};
const fmtSize=n=>n>=1048576?(n/1048576).toFixed(1)+' MB':Math.max(1,Math.round((n||0)/1024))+' KB';
function EstimateFiles({doc,setDoc}){
  const files=doc.files||[];
  const setFiles=fl=>setDoc(o=>({...o,files:fl}));
  const add=async()=>{if(!api.fileAdd){hpfAlert('Adding files works in the desktop app.');return}
    try{const got=await api.fileAdd({pid:doc.id,scope:'estimate'});if(got&&got.length)setFiles([...got.map(g=>({...g,by:CURRENT_USER?CURRENT_USER.name:''})),...files])}catch(e){hpfAlert('Could not add the file(s).')}};
  const open=async f=>{const r=await api.fileOpen({rel:f.rel});if(r==='missing')hpfAlert('That file is no longer in the data folder.');else if(r&&r!=='ok')hpfAlert('Could not open the file: '+r)};
  const del=async f=>{if(!hpfConfirm(`Remove "${f.name}" from this estimate? The stored copy is deleted from the data folder.`))return;try{await api.fileDelete({rel:f.rel})}catch{}setFiles(files.filter(x=>x.id!==f.id))};
  return <><div className="bar"><p className="caption" style={{margin:0}}>Drawing packages, signed POs, spec sheets — anything worth keeping with this estimate.</p><button className="orange" onClick={add}>Upload file</button></div>
    {files.length>0&&<table><thead><tr><th>File</th><th>Type</th><th>Size</th><th>Added</th><th></th></tr></thead><tbody>{files.map(f=><tr key={f.id}><td><b>{f.name}</b></td><td>{(f.ext||'').toUpperCase()}</td><td>{fmtSize(f.size)}</td><td>{new Date(f.addedAt).toLocaleDateString()}{f.by?` · ${f.by}`:''}</td><td><button className="text" onClick={()=>open(f)}>Open</button><button className="text" onClick={()=>api.fileShow({rel:f.rel})}>Show in folder</button><button className="text danger" onClick={()=>del(f)}>Remove</button></td></tr>)}</tbody></table>}
    {!files.length&&<div className="empty">No files yet. Upload a PDF, drawing, or other document for this estimate. (Added files save to disk right away, but save the estimate too so the list itself isn't lost.)</div>}</>;
}
function ProjectFiles({data,pid,update,log}){
  const p=data.projects.find(x=>x.id===pid),files=(p&&p.files)||[];
  if(!p)return <p className="caption">Save the project first, then you can add PDF and DWG files to it.</p>;
  const setFiles=(fl,msg)=>update({projects:data.projects.map(x=>x.id===pid?{...x,files:fl}:x),...log(msg)});
  const add=async()=>{if(!api.fileAdd){hpfAlert('Adding files works in the desktop app.');return}
    try{const got=await api.fileAdd({pid});if(got&&got.length)setFiles([...got.map(g=>({...g,by:CURRENT_USER?CURRENT_USER.name:''})),...files],`Added ${got.length} file${got.length===1?'':'s'} to ${p.name}`)}catch(e){hpfAlert('Could not add the file(s).')}};
  const open=async f=>{const r=await api.fileOpen({rel:f.rel});if(r==='missing')hpfAlert('That file is no longer in the data folder.');else if(r&&r!=='ok')hpfAlert('Could not open the file: '+r)};
  const del=async f=>{if(!hpfConfirm(`Remove "${f.name}" from this project? The stored copy is deleted from the data folder.`))return;try{await api.fileDelete({rel:f.rel})}catch{}setFiles(files.filter(x=>x.id!==f.id),`Removed file ${f.name} from ${p.name}`)};
  return <section className="card chartCard"><div className="bar"><h2>Project files · PDF and DWG</h2><button className="orange" onClick={add}>Upload PDF / DWG</button></div>
    <p className="caption">Files are copied into the app's data folder (the files folder). Open uses your computer's PDF viewer, or AutoCAD / DWG viewer for drawings.</p>
    {files.length>0&&<table><thead><tr><th>File</th><th>Type</th><th>Size</th><th>Added</th><th></th></tr></thead><tbody>{files.map(f=><tr key={f.id}><td><b>{f.name}</b></td><td>{(f.ext||'').toUpperCase()}</td><td>{fmtSize(f.size)}</td><td>{new Date(f.addedAt).toLocaleDateString()}{f.by?` · ${f.by}`:''}</td><td><button className="text" onClick={()=>open(f)}>Open</button><button className="text" onClick={()=>api.fileShow({rel:f.rel})}>Show in folder</button><button className="text danger" onClick={()=>del(f)}>Remove</button></td></tr>)}</tbody></table>}
    {!files.length&&<div className="empty">No files yet. Upload PDF or DWG drawings for this project.</div>}</section>;
}
const nextWk=iso=>{let d=dnum(iso)+1;while([0,6].includes(new Date(d*864e5).getUTCDay()))d++;return dstr(d)};
const durH=t=>t.dh!=null&&t.dh!==''?Math.max(0,+t.dh||0):Math.max(0,(+t.days||0)*24);
// Shop hours: a company-wide working-hours window (start/end clock time, which
// weekdays count), used to auto-split a task's work-hours across only the hours the
// shop is actually open, instead of one naive continuous block. Disabled (or missing)
// falls back to the old behavior of a single continuous segment.
const shopOf=company=>{
  const s={...DEFAULT_SHOP_HOURS,...((company&&company.shopHours)||{})};
  const days=Array.isArray(s.days)&&s.days.length===7?s.days:DEFAULT_SHOP_HOURS.days;
  const[sh,sm]=String(s.start||'08:00').split(':').map(Number),[eh,em]=String(s.end||'16:30').split(':').map(Number);
  const startFrac=(sh||0)+(sm||0)/60,endFrac=(eh||0)+(em||0)/60;
  return{enabled:!!s.enabled,start:s.start,end:s.end,days,startFrac,endFrac,span:Math.max(0,endFrac-startFrac)};
};
// Moves an hour value forward (never back) to the next instant the shop is actually
// open, or leaves it alone if it already falls inside an open window (or shop hours
// are off). Used both to start laying out a task's own segments and to make sure a
// task the automatic cascade pushes out lands exactly on an open instant, not at the
// literal (possibly after-hours) moment its predecessor happens to finish.
const alignToShop=(es0,shop)=>{
  if(!shop||!shop.enabled)return es0;
  let day=Math.floor(es0/24),hourInDay=es0-day*24;
  for(let guard=0;guard<4000;guard++){
    const dow=new Date(day*864e5).getUTCDay();
    if(shop.days[dow]){if(hourInDay<shop.startFrac)hourInDay=shop.startFrac;if(hourInDay<shop.endFrac)return day*24+hourInDay}
    day++;hourInDay=shop.startFrac;
  }
  return es0;
};
const splitToShop=(es0,dur,shop)=>{
  if(!shop||!shop.enabled||shop.span<=1e-9||dur<=0)return[{es:es0,dur:Math.max(0,dur)}];
  let day=Math.floor(es0/24),hourInDay=es0-day*24;
  for(let guard=0;guard<4000;guard++){
    const dow=new Date(day*864e5).getUTCDay();
    if(shop.days[dow]){if(hourInDay<shop.startFrac)hourInDay=shop.startFrac;if(hourInDay<shop.endFrac)break}
    day++;hourInDay=shop.startFrac;
  }
  const segs=[];let remaining=dur;
  for(let guard=0;guard<4000&&remaining>1e-9;guard++){
    const dow=new Date(day*864e5).getUTCDay();
    if(!shop.days[dow]){day++;hourInDay=shop.startFrac;continue}
    const avail=shop.endFrac-hourInDay;
    if(avail<=1e-9){day++;hourInDay=shop.startFrac;continue}
    const take=Math.min(avail,remaining);
    segs.push({es:day*24+hourInDay,dur:take});
    remaining-=take;hourInDay+=take;
  }
  return segs.length?segs:[{es:es0,dur}];
};
function plan(ts,shop){
  const leaf=ts.filter(t=>!t.phase),by={};leaf.forEach(t=>{const sg=segsOf(t,shop),es=Math.min(...sg.map(g=>g.es)),ef=Math.max(...sg.map(g=>g.es+g.dur)),work=sg.reduce((a,g)=>a+g.dur,0);by[t.id]={t,es,dur:ef-es,work,segs:sg,ef,bound:-Infinity,ls:0,lf:0,float:0,crit:false,conflict:false}});
  const preds=t=>(t.deps||[]).filter(d=>by[d.id]),indeg={},succ={};leaf.forEach(t=>{indeg[t.id]=0;succ[t.id]=[]});
  leaf.forEach(t=>preds(t).forEach(d=>{indeg[t.id]++;succ[d.id].push({id:t.id,type:d.type||'FS',lag:(+d.lag||0)*24})}));
  const q=leaf.filter(t=>!indeg[t.id]).map(t=>t.id),order=[];while(q.length){const id=q.shift();order.push(id);succ[id].forEach(x=>{if(--indeg[x.id]===0)q.push(x.id)})}
  if(order.length<leaf.length)return{by,order:leaf.map(t=>t.id),cyc:true,end:0};
  const bnd=(p,ty,lag,dur)=>ty==='SS'?p.es+lag:ty==='FF'?p.ef+lag-dur:ty==='SF'?p.es+lag-dur:p.ef+lag;
  order.forEach(id=>{const n=by[id];preds(n.t).forEach(d=>{n.bound=Math.max(n.bound,bnd(by[d.id],d.type||'FS',(+d.lag||0)*24,n.dur))});n.conflict=n.bound>n.es+1e-6});
  const end=Math.max(0,...Object.values(by).map(n=>n.ef));
  [...order].reverse().forEach(id=>{const n=by[id];let lf=end;succ[id].forEach(x=>{const m=by[x.id],lim=x.type==='SS'?m.ls-x.lag+n.dur:x.type==='FF'?m.lf-x.lag:x.type==='SF'?m.lf-x.lag+n.dur:m.ls-x.lag;lf=Math.min(lf,lim)});n.lf=lf;n.ls=lf-n.dur;n.float=n.ls-n.es;n.crit=n.float<=1e-6});
  return{by,order,cyc:false,end};
}
// Automatically pushes out any task in project `pid` that starts before its
// predecessors allow, and (because it walks the whole topological order in one pass)
// cascades that push through every chain of successors — the same math "Apply
// dependencies" ran manually, now run after every edit so a change to one task moves
// all the tasks that depend on it without a separate click. A dependency loop is left
// untouched (nothing to cascade safely); the conflict highlighting stays as the
// fallback for that case.
const cascadeProject=(all,pid,shop)=>{
  const ts2=all.filter(t=>t.projectId===pid),Pn=plan(ts2,shop);
  if(Pn.cyc)return all;
  const adj={};
  Pn.order.forEach(id=>{const n=Pn.by[id];let es=n.es;(n.t.deps||[]).forEach(d=>{const q=Pn.by[d.id];if(!q)return;const pes=adj[d.id]??q.es,pef=pes+q.dur,lag=(+d.lag||0)*24;es=Math.max(es,d.type==='SS'?pes+lag:d.type==='FF'?pef+lag-n.dur:d.type==='SF'?pes+lag-n.dur:pef+lag)});adj[id]=es>n.es+1e-6?alignToShop(es,shop):es});
  return all.map(t=>{if(t.projectId!==pid)return t;const n=Pn.by[t.id];if(!n||adj[t.id]===undefined||Math.abs(adj[t.id]-n.es)<=1e-6)return t;return shiftTask(t,adj[t.id]-n.es)});
};
function PopGantt({data,update,log}){
  const[pid,setPid]=useState(new URLSearchParams(window.location.search).get('pid')||data.projects[0]?.id||''),p=data.projects.find(x=>x.id===pid);
  useEffect(()=>{document.title=p?`Gantt · ${p.name}`:'Gantt'},[p&&p.name]);
  return <div className="popout"><main><div className="bar"><div><p>GANTT</p><h1>{p?p.name:'Choose a project'}</h1></div><div className="actions"><select style={{width:280}} value={pid} onChange={e=>setPid(e.target.value)}><option value="">Choose a project…</option>{data.projects.map(x=><option key={x.id} value={x.id}>{x.name||x.number}</option>)}</select><button onClick={()=>window.close()}>Close window</button></div></div>
    <TasksTab data={data} update={update} log={log} pid={pid} embedded/></main></div>;
}
function reorderTask(all,draggedId,overId,before){
  if(draggedId===overId)return null;
  const dragged=all.find(t=>t.id===draggedId),over=all.find(t=>t.id===overId);
  if(!dragged||!over||dragged.projectId!==over.projectId)return null;
  const pid2=dragged.projectId,ts2=all.filter(t=>t.projectId===pid2),phaseIds=new Set(ts2.filter(t=>t.phase).map(t=>t.id));
  const groupOf=t=>t.phase?'top':(t.parentId&&phaseIds.has(t.parentId)?t.parentId:'top');
  const group=over.phase?'top':groupOf(over);
  if(dragged.phase&&group!=='top')return null;
  const newParentId=group==='top'?'':group;
  const members=ts2.filter(t=>t.id!==dragged.id&&groupOf(t)===group).sort((a,b)=>(a.ord??0)-(b.ord??0));
  const overIdx=members.findIndex(t=>t.id===over.id);
  if(overIdx<0)return null;
  const insertIdx=before?overIdx:overIdx+1;
  const newMembers=[...members.slice(0,insertIdx),dragged,...members.slice(insertIdx)];
  const ordById=new Map(newMembers.map((t,i)=>[t.id,i]));
  return all.map(t=>ordById.has(t.id)?{...t,ord:ordById.get(t.id),...(t.id===dragged.id?{parentId:newParentId}:{})}:t);
}
const GCOLW_DEFAULT={task:108,owner:50,start:90,time:60,length:64,pct:38,status:92,slack:48};
const GCOLW_KEY='hpf_gantt_colw';
function loadColW(){try{const s=JSON.parse(localStorage.getItem(GCOLW_KEY)||'{}');return{...GCOLW_DEFAULT,...s}}catch(e){return{...GCOLW_DEFAULT}}}
const taskCrit=(t,n)=>t.critOverride===true?true:t.critOverride===false?false:!!(n&&n.crit);
const TEMPLATE_PRESETS=['Signature','Free Standing','Perfect Fit','Wall Mount','Transporter','Additional Signature Units','Additional Perfect Fit Units'];
function TasksTab({data,update,log,pid,embedded}){
  const p=data.projects.find(x=>x.id===pid),all=data.tasks,ts=all.filter(t=>t.projectId===pid),shop=shopOf(data.company);
  const[over,setOver]=useState(false),[gp,setGp]=useState(null),[splitN,setSplitN]=useState(2),[zoom,setZoom]=useState('week'),[base,setBase]=useState(false),[sel,setSel]=useState(''),[col,setCol]=useState({}),[drag,setDrag]=useState(null),[rowDrag,setRowDrag]=useState(null),[colW,setColW]=useState(loadColW),[resizing,setResizing]=useState(false),[gtip,setGtip]=useState(null),[tplSrc,setTplSrc]=useState(''),[saveName,setSaveName]=useState(TEMPLATE_PRESETS[0]),[saveCustom,setSaveCustom]=useState(''),dr=useRef(null),dr2=useRef(null),dr3=useRef(null),lt=useRef({}),gr=useRef(null),detRef=useRef(null);
  const tipOn=(e,text)=>setGtip({x:e.clientX,y:e.clientY,text}),tipMove=e=>setGtip(tp=>tp?{...tp,x:e.clientX,y:e.clientY}:tp),tipOff=()=>setGtip(null);
  const pph={hour:40,day:40/24,week:16/24,month:5/24,quarter:2/24}[zoom],step=zoom==='hour'?0.5:24,hv=zoom==='hour';lt.current={...lt.current,all,update,shop,pid};
  useEffect(()=>{if(!drag)return;
    const mv=e=>{const d=dr.current;if(!d)return;const nd={...d,dd:Math.round((e.clientX-d.x0)/pph/step)*step};dr.current=nd;setDrag(nd)};
    const up=()=>{const d=dr.current;dr.current=null;setDrag(null);if(!d)return;if(!d.dd){setSel(d.id);return}const{all:a,update:u,shop:sh,pid:pd}=lt.current;
      const next=a.map(t=>t.id!==d.id?t:d.mode==='move'?shiftTask(t,d.dd):resizeTask(t,d.dd));
      u({tasks:cascadeProject(next,pd,sh)})};
    window.addEventListener('mousemove',mv);window.addEventListener('mouseup',up);return()=>{window.removeEventListener('mousemove',mv);window.removeEventListener('mouseup',up)}},[!!drag,pph,step]);
  useEffect(()=>{if(!rowDrag)return;
    const mv=e=>{const tr=document.elementFromPoint(e.clientX,e.clientY)?.closest('tr[data-tid]');if(!tr)return;const oid=tr.getAttribute('data-tid'),d=dr2.current;
      if(!d)return;if(oid===d.id){const nd={...d,overId:null};dr2.current=nd;setRowDrag(nd);return}
      const r=tr.getBoundingClientRect(),before=(e.clientY-r.top)<r.height/2,nd={...d,overId:oid,before};dr2.current=nd;setRowDrag(nd)};
    const up=()=>{const d=dr2.current;dr2.current=null;setRowDrag(null);if(d&&d.overId){const{all:a,update:u}=lt.current,r=reorderTask(a,d.id,d.overId,d.before);if(r)u({tasks:r})}};
    window.addEventListener('mousemove',mv);window.addEventListener('mouseup',up);return()=>{window.removeEventListener('mousemove',mv);window.removeEventListener('mouseup',up)}},[!!rowDrag]);
  useEffect(()=>{if(!resizing)return;
    const mv=e=>{const d=dr3.current;if(!d)return;const w=Math.max(30,d.w0+(e.clientX-d.x0));d.liveW=w;setColW(cw=>({...cw,[d.key]:w}))};
    const up=()=>{const d=dr3.current;dr3.current=null;if(d&&d.liveW!=null){try{localStorage.setItem(GCOLW_KEY,JSON.stringify({...loadColW(),[d.key]:d.liveW}))}catch(e){}}setResizing(false)};
    window.addEventListener('mousemove',mv);window.addEventListener('mouseup',up);return()=>{window.removeEventListener('mousemove',mv);window.removeEventListener('mouseup',up)}},[resizing]);
  useEffect(()=>{if(gr.current)gr.current.scrollLeft=Math.max(0,(lt.current.todayX||0)-140)},[zoom,pid]);
  useEffect(()=>{if(sel&&detRef.current&&detRef.current.scrollIntoView)detRef.current.scrollIntoView({behavior:'smooth',block:'nearest'})},[sel]);
  useEffect(()=>{if(!over)return;const k=e=>{if(e.key==='Escape')setOver(false)};window.addEventListener('keydown',k);return()=>window.removeEventListener('keydown',k)},[over]);
  if(!p)return <p className="notice">Choose a project above (or create one on the Projects tab) to plan its tasks.</p>;
  if(over)return <div className="overlay"><div className="ovbar"><b>{p.name} · Gantt</b><button onClick={()=>setOver(false)}>Close (Esc)</button></div><div className="ovbody"><TasksTab data={data} update={update} log={log} pid={pid} embedded/></div></div>;
  const popOut=async()=>{const u=CURRENT_USER;if(api.popout){try{await api.popout({pid,authId:u?u.id:'',authH:u?u.hash.slice(0,16):''});return}catch(e){}}setOver(true)};
  const P=plan(ts,shop),nw=new Date(),nowH=dnum(today())*24+nw.getHours()+nw.getMinutes()/60,set=(id,patch)=>update({tasks:cascadeProject(all.map(t=>t.id===id?{...t,...patch}:t),pid,shop)});
  const add=kind=>{const lv=ts.filter(t=>!t.phase),last=lv.map(t=>t.start).filter(okDate).sort().pop()||(okDate(p.start)?p.start:today()),n=lv.length+1,id=nid(),ord=Math.max(0,...ts.map(x=>+x.ord||0))+1;update({tasks:[...all,{id,projectId:pid,code:kind==='phase'?'':`T${String(n).padStart(2,'0')}`,name:kind==='phase'?'New phase':kind==='ms'?'Milestone':'New task',phase:kind==='phase',ms:kind==='ms',parentId:'',ord,start:last,startTime:'08:00',days:kind==='ms'?0:5,assignee:'',status:'Not Started',pct:0,hours:'',notes:'',deps:[],baseline:null}],...log(`Added ${kind==='phase'?'phase':'task'} to ${p.name}`)});if(kind!=='phase')setSel(id)};
  const del=t=>{if(hpfConfirm(`Delete "${t.name}"?`))update({tasks:all.filter(x=>x.id!==t.id).map(x=>x.parentId===t.id?{...x,parentId:''}:{...x,deps:(x.deps||[]).filter(d=>d.id!==t.id)})})};
  const templates=data.taskTemplates||[];
  const otherProjects=data.projects.filter(x=>x.id!==pid&&all.some(t=>t.projectId===x.id));
  const applyTasks=(srcTasks,label)=>{
    if(!srcTasks.length){hpfAlert(`"${label}" has no tasks to copy.`);return}
    if(!hpfConfirm(`Copy ${srcTasks.length} task${srcTasks.length===1?'':'s'} from "${label}" as a template into "${p.name}"? They'll be added alongside anything already here, with status reset to Not Started.`))return;
    const starts=srcTasks.map(t=>t.segs&&t.segs.length?toH(t.segs[0].start,t.segs[0].time):toH(t.start,t.startTime)),minH=Math.min(...starts);
    const destStart=toH(okDate(p.start)?p.start:today(),'08:00'),offset=destStart-minH;
    const idMap={};srcTasks.forEach(t=>{idMap[t.id]=nid()});
    const baseOrd=Math.max(0,...ts.map(x=>+x.ord||0)),shift=(d,tm,h)=>fromH(toH(d,tm)+h);
    const newTasks=srcTasks.map((t,i)=>{
      const r0=shift(t.start,t.startTime,offset),segs=t.segs&&t.segs.length?t.segs.map(g=>{const r=shift(g.start,g.time,offset);return{start:r.date,time:r.time,dh:g.dh}}):null;
      return{...t,id:idMap[t.id],projectId:pid,parentId:t.parentId?(idMap[t.parentId]||''):'',ord:baseOrd+1+i,start:r0.date,startTime:r0.time,segs,status:'Not Started',pct:0,baseline:null,critOverride:t.critOverride??null,deps:(t.deps||[]).filter(d=>idMap[d.id]).map(d=>({...d,id:idMap[d.id]}))};
    });
    update({tasks:[...all,...newTasks],...log(`Copied ${newTasks.length} task${newTasks.length===1?'':'s'} from ${label} as a template into ${p.name}`)});
  };
  const useTemplate=()=>{
    if(!tplSrc)return;const[kind,id]=tplSrc.split(':');
    if(kind==='proj'){const src=data.projects.find(x=>x.id===id);if(!src)return;applyTasks(all.filter(t=>t.projectId===id),src.name)}
    else{const tpl=templates.find(x=>x.id===id);if(!tpl)return;applyTasks(tpl.tasks,tpl.name)}
    setTplSrc('');
  };
  const saveAsTemplate=()=>{
    const name=(saveName==='__custom__'?saveCustom:saveName).trim();
    if(!name){hpfAlert('Choose or type a template name.');return}
    if(!ts.length){hpfAlert("This project has no tasks yet to save as a template.");return}
    const existing=templates.find(x=>x.name===name);
    if(existing&&!hpfConfirm(`A template named "${name}" already exists. Replace it with this project's current tasks?`))return;
    const nt={id:existing?existing.id:nid(),name,tasks:ts.map(t=>({...t})),savedFrom:p.name,savedAt:Date.now()};
    update({taskTemplates:existing?templates.map(x=>x.name===name?nt:x):[nt,...templates],...log(`Saved "${p.name}"'s tasks as the "${name}" template`)});
    setSaveCustom('');
  };
  const delTemplate=t=>{if(hpfConfirm(`Delete the "${t.name}" template? This cannot be undone.`))update({taskTemplates:templates.filter(x=>x.id!==t.id),...log(`Deleted template "${t.name}"`)})};
  const applyDeps=()=>{if(P.cyc){hpfAlert('The dependencies form a loop. Remove one to continue.');return}const adj={};
    P.order.forEach(id=>{const n=P.by[id];let es=n.es;(n.t.deps||[]).forEach(d=>{const q=P.by[d.id];if(!q)return;const pes=adj[d.id],pef=pes+q.dur,lag=(+d.lag||0)*24;es=Math.max(es,d.type==='SS'?pes+lag:d.type==='FF'?pef+lag-n.dur:d.type==='SF'?pes+lag-n.dur:pef+lag)});adj[id]=es});
    const moved=t=>t.projectId===pid&&!t.phase&&adj[t.id]!==undefined&&Math.abs(adj[t.id]-P.by[t.id].es)>1e-6,n=ts.filter(moved).length;
    if(!n){hpfAlert('Every task already respects its dependencies.');return}
    update({tasks:all.map(t=>{if(!moved(t))return t;return shiftTask(t,adj[t.id]-P.by[t.id].es)}),...log(`Rescheduled ${n} tasks by dependencies in ${p.name}`)})};
  const setBaseline=()=>{if(ts.some(t=>t.baseline)&&!hpfConfirm('Replace the existing baseline?'))return;update({tasks:all.map(t=>t.projectId===pid&&!t.phase?{...t,baseline:{start:t.start,time:T0(t.startTime),days:+t.days||0,dh:t.dh??null}}:t),...log(`Set schedule baseline for ${p.name}`)})};
  const ordMap=new Map(ts.map((t,i)=>[t.id,t.ord??i])),byOrd=(a,b)=>ordMap.get(a.id)-ordMap.get(b.id);
  const phases=ts.filter(t=>t.phase).sort(byOrd),loose=ts.filter(t=>!t.phase&&!phases.some(x=>x.id===t.parentId)).sort(byOrd),kids=id=>ts.filter(t=>t.parentId===id).sort(byOrd);
  const top=[...phases,...loose].sort(byOrd);
  const rows=top.flatMap(x=>x.phase?[x,...(col[x.id]?[]:kids(x.id))]:[x]),idx={};rows.forEach((t,i)=>{idx[t.id]=i});
  const geo=n=>{const d=drag&&drag.id===n.t.id?drag:null;let sg=n.segs.map(g=>({...g}));
    if(d&&d.mode==='move')sg=sg.map(g=>({...g,es:g.es+d.dd}));
    if(d&&d.mode==='resize'){const k=sg.reduce((mm,g,i)=>g.es+g.dur>sg[mm].es+sg[mm].dur?i:mm,0);sg[k].dur=Math.max(0,sg[k].dur+d.dd)}
    const es=Math.min(...sg.map(g=>g.es)),ef=Math.max(...sg.map(g=>g.es+g.dur));return{es,ef,dur:ef-es,segs:sg}};
  const setStart=(t,v)=>update({tasks:all.map(x=>x.id!==t.id?x:(x.segs&&x.segs.length)?shiftTask(x,toH(v,x.segs[0].time)-toH(x.segs[0].start,x.segs[0].time)):{...x,start:v})});
  const setTime=(t,v)=>update({tasks:all.map(x=>x.id!==t.id?x:(x.segs&&x.segs.length)?shiftTask(x,toH(x.segs[0].start,v)-toH(x.segs[0].start,x.segs[0].time)):{...x,startTime:v})});
  const segsList=t=>t.segs&&t.segs.length?t.segs:[{start:t.start,time:T0(t.startTime),dh:durH(t)}];
  const saveSegs=(t,segs)=>{const sorted=segs.map(g=>({start:g.start,time:T0(g.time),dh:+g.dh||0})).sort((a,b)=>toH(a.start,a.time)-toH(b.start,b.time)),w=sorted.reduce((a,g)=>a+g.dh,0);set(t.id,{segs:sorted.length>1?sorted:null,start:sorted[0].start,startTime:sorted[0].time,dh:w,days:Number((w/24).toFixed(4))})};
  const addPart=(t,sg)=>{const last=sg[sg.length-1];saveSegs(t,[...sg,{start:nextWk(last.start),time:last.time,dh:4}])};
  const splitEven=(t,sg,n)=>{const tot=sg.reduce((a,g)=>a+(+g.dh||0),0),each=Math.max(0.5,Math.round(tot/n*2)/2),first=sg[0],out=[];let d=first.start;for(let k=0;k<n;k++){out.push({start:d,time:first.time,dh:k<n-1?each:Math.max(0.5,Math.round((tot-each*(n-1))*2)/2)});d=nextWk(d)}saveSegs(t,out)};
  const leafN=Object.values(P.by),bl=ts.filter(t=>t.baseline),bS=t=>toH(t.baseline.start,t.baseline.time),bE=t=>bS(t)+durH(t.baseline);
  let minH,maxH;const starts=[...leafN.map(n=>n.es),...bl.map(bS)],ends=[...leafN.map(n=>geo(n).ef),...bl.map(bE)];
  if(hv){minH=Math.floor(Math.min(nowH,...starts)/24)*24;maxH=Math.min(Math.max(nowH+24,...ends)+6,minH+24*21)}else{minH=Math.floor((Math.min(nowH,...starts)-72)/24)*24;maxH=Math.max(nowH+14*24,...ends)+240}
  const HD=40,RH=34,BH=18,W=Math.max(200,(maxH-minH)*pph),H=HD+rows.length*RH,X=h=>(h-minH)*pph,Y=i=>HD+i*RH;lt.current.todayX=X(nowH);
  const ticks=[];if(hv){for(let h=minH;h<=maxH;h+=0.5){const hr=h%24,dt=new Date(h*36e5),whole=Number.isInteger(h);ticks.push({h,l:whole?String(hr):'',half:!whole,day:hr===0?`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`:''})}}
  else for(let d=Math.floor(minH/24);d<=Math.ceil(maxH/24);d++){const dt=new Date(d*864e5),dy=dt.getUTCDate();if(zoom==='day')ticks.push({h:d*24,l:dy});else if(zoom==='week'&&dt.getUTCDay()===1)ticks.push({h:d*24,l:`${MON[dt.getUTCMonth()]} ${dy}`});else if(zoom==='month'&&dy===1)ticks.push({h:d*24,l:`${MON[dt.getUTCMonth()]} '${String(dt.getUTCFullYear()).slice(2)}`});else if(zoom==='quarter'&&dy===1&&dt.getUTCMonth()%3===0)ticks.push({h:d*24,l:`Q${dt.getUTCMonth()/3+1} ${dt.getUTCFullYear()}`})}
  const weekends=[];for(let d=Math.floor(minH/24);d<=Math.ceil(maxH/24);d++){const dw=new Date(d*864e5).getUTCDay();if(dw===0||dw===6)weekends.push(d*24)}
  const color=t=>t.status==='Complete'?'#2e9e5b':t.status==='Blocked'?'#d64545':t.status==='In Progress'?'var(--c0)':'#8a97a8';
  const late=n=>n.t.status!=='Complete'&&n.ef<nowH,lateN=leafN.filter(late),blocked=ts.filter(t=>t.status==='Blocked'),conf=leafN.filter(n=>n.conflict);
  const tot=leafN.reduce((a,n)=>a+n.work,0),done=leafN.reduce((a,n)=>a+n.work*(n.t.status==='Complete'?100:+n.t.pct||0)/100,0);
  const sT=ts.find(t=>t.id===sel),setDeps=(t,deps)=>{if(plan(ts.map(x=>x.id===t.id?{...x,deps}:x),shop).cyc){hpfAlert('That would create a loop of dependencies.');return}set(t.id,{deps})};
  const startDrag=(e,t,n,mode)=>{const d={id:t.id,mode,x0:e.clientX,es0:n.es,dur0:n.dur,dd:0};dr.current=d;setDrag(d)};
  const fit=()=>{const sp=(Math.max(nowH,...ends)-Math.min(nowH,...starts))/24,z=sp<=21?'day':sp<=140?'week':sp<=700?'month':'quarter';setZoom(z);setTimeout(()=>{if(gr.current)gr.current.scrollLeft=0},60)};
  const slack=h=>hv?`${+h.toFixed(1)} h`:`${+(h/24).toFixed(1)} d`;
  return <>
    {P.cyc&&<p className="notice">The dependencies form a loop, so the critical path can't be calculated. Remove one dependency.</p>}
    {conf.length>0&&<p className="notice">{conf.length} task{conf.length===1?' starts':'s start'} before {conf.length===1?'its':'their'} predecessors allow: {conf.map(n=>n.t.name).join(', ')}. Use “Apply dependencies” to push them out.</p>}
    {lateN.length>0&&<p className="notice">{lateN.length} late task{lateN.length===1?'':'s'}: {lateN.map(n=>n.t.name).join(', ')}.</p>}
    {blocked.length>0&&<p className="notice">Blocked: {blocked.map(t=>t.name).join(', ')}.</p>}
    <div className="gantt">
      <div className="gtop">
        <div className="gctl">
          <div className="gmetrics2"><Metric value={leafN.length} label="Tasks"/><Metric value={`${tot?Math.round(done/tot*100):0}%`} label="Complete"/><Metric value={P.cyc?'Loop!':leafN.filter(n=>taskCrit(n.t,n)&&(n.t.deps?.length||leafN.some(m=>(m.t.deps||[]).some(d=>d.id===n.t.id)))).length} label="Critical path"/><Metric value={leafN.length?fromH(P.end).date:'—'} label="Planned finish"/></div>
          <div className="adds"><button onClick={()=>add('phase')}>+ Phase</button><button onClick={()=>add('task')}>+ Task</button><button onClick={()=>add('ms')}>+ Milestone</button></div>
          {(otherProjects.length>0||templates.length>0)&&<div className="adds" title="Copy another project's phases and tasks, or a saved template, in as a starting point — shifted to this project's dates"><select value={tplSrc} onChange={e=>setTplSrc(e.target.value)} style={{maxWidth:170}}><option value="">Use as template…</option>{otherProjects.length>0&&<optgroup label="Projects">{otherProjects.map(x=><option key={x.id} value={'proj:'+x.id}>{x.name}</option>)}</optgroup>}{templates.length>0&&<optgroup label="Saved templates">{templates.map(x=><option key={x.id} value={'tpl:'+x.id}>{x.name}</option>)}</optgroup>}</select><button disabled={!tplSrc} onClick={useTemplate}>Copy in</button></div>}
          <div className="adds" title="Save this project's current tasks as a reusable named template"><select value={saveName} onChange={e=>setSaveName(e.target.value)} style={{maxWidth:170}}>{TEMPLATE_PRESETS.map(x=><option key={x}>{x}</option>)}<option value="__custom__">Custom name…</option></select>{saveName==='__custom__'&&<input placeholder="Template name" value={saveCustom} onChange={e=>setSaveCustom(e.target.value)} style={{maxWidth:140}}/>}<button onClick={saveAsTemplate}>Save as template</button></div>
          {templates.length>0&&<div className="adds" style={{flexWrap:'wrap'}}><span className="caption" style={{margin:0}}>Saved:</span>{templates.map(x=><span key={x.id} className="check" style={{margin:0}} title={x.savedFrom?`From ${x.savedFrom}`:''}>{x.name}<button type="button" className="text danger" style={{padding:'0 0 0 4px'}} onClick={()=>delTemplate(x)}>×</button></span>)}</div>}
          <div className="adds"><button onClick={applyDeps}>Apply dependencies</button><button onClick={setBaseline}>Set baseline</button>{!embedded&&<button onClick={popOut} title="Open the Gantt in its own window">Pop out</button>}</div>
          <div className="adds"><label className="check" style={{margin:0}}><input type="checkbox" checked={base} onChange={e=>setBase(e.target.checked)}/>Show baseline</label></div>
          <div className="adds" style={{marginTop:'auto'}}><div className="seg" role="group" aria-label="Chart scale">{[['day','Day'],['week','Week'],['month','Month'],['quarter','Quarter']].map(([z,l])=><button key={z} className={zoom===z?'on':''} aria-pressed={zoom===z} onClick={()=>setZoom(z)}>{l}</button>)}</div></div>
          <div className="adds"><button className={zoom==='hour'?'on':''} aria-pressed={zoom==='hour'} onClick={()=>setZoom('hour')}>Hour</button></div>
          <div className="adds"><button onClick={()=>{if(gr.current)gr.current.scrollLeft=Math.max(0,(lt.current.todayX||0)-140)}} title="Scroll the chart to today">Today</button><button onClick={fit} title="Pick the scale that shows the whole project">Fit all</button></div>
          <div className="adds"><button onClick={()=>setGp('preview')}>Print preview</button><button onClick={()=>setGp('pdf')}>Save PDF</button></div>
        </div>
        <div className="gl">{!rows.length?<div className="empty">No tasks yet. Use + Phase, + Task or + Milestone to the left, then fill in the task's details.</div>:<table><thead><tr>{[['task','Task',null],['owner','Owner',null],['start','Start',null],...(hv?[['time','Time',null]]:[]),['length','Length','How long the task takes. Type 3d, 4h or 90m.'],['pct','%',null],['status','Status',null],['slack','Slack','How long the task can slip without delaying the project finish']].map(([key,label,title])=><th key={key} style={{width:colW[key],position:'relative'}} title={title||undefined}>{label}<span className="colrs" onMouseDown={e=>{e.preventDefault();e.stopPropagation();dr3.current={key,x0:e.clientX,w0:colW[key]};setResizing(true)}}/></th>)}{bl.length>0&&<th style={{width:38}}>Var</th>}<th style={{width:58}}></th></tr></thead><tbody>
      {rows.map(t=>{if(t.phase){const ch=kids(t.id).map(c=>P.by[c.id]).filter(Boolean);return <tr key={t.id} data-tid={t.id} className={rowDrag&&rowDrag.overId===t.id?(rowDrag.before?'drag-before':'drag-after'):''}><td colSpan={6+(hv?1:0)+(bl.length?1:0)} style={{background:'var(--bg)'}}><button type="button" className="draghandle" title="Drag to reorder" onMouseDown={e=>{e.preventDefault();dr2.current={id:t.id,overId:null,before:true};setRowDrag(dr2.current)}}>⠿</button><button className="text" onClick={()=>setCol({...col,[t.id]:!col[t.id]})}>{col[t.id]?'▸':'▾'}</button><input type="color" value={t.color||'#0f2a5e'} onClick={e=>e.stopPropagation()} onChange={e=>set(t.id,{color:e.target.value})} title="Phase color" className="phasecolor"/><Cell style={{width:'60%',fontWeight:700,display:'inline-block'}} value={t.name} onCommit={v=>set(t.id,{name:v})}/>{ch.length>0&&<small>{fromH(Math.min(...ch.map(n=>n.es))).date} → {fromH(Math.max(...ch.map(n=>n.ef))).date}</small>}</td><td><button className="text danger" onClick={()=>del(t)}>×</button></td></tr>}
        const n=P.by[t.id],bv=t.baseline?n.ef-bE(t):null;
        return <tr key={t.id} data-tid={t.id} className={(taskCrit(t,n)&&!P.cyc?'crit ':'')+(n.conflict?'conflict ':'')+(sel===t.id?'sel':'')+(rowDrag&&rowDrag.overId===t.id?(rowDrag.before?' drag-before':' drag-after'):'')} title={n.conflict?"This task starts before its predecessor allows — use \"Apply dependencies\" to fix it.":undefined} onClick={e=>{if(!e.target.closest('button'))setSel(t.id)}}><td><button type="button" className="draghandle" title="Drag to reorder" onMouseDown={e=>{e.preventDefault();e.stopPropagation();dr2.current={id:t.id,overId:null,before:true};setRowDrag(dr2.current)}}>⠿</button><Cell value={t.name} onCommit={v=>set(t.id,{name:v})}/></td><td><Cell value={t.assignee} onCommit={v=>set(t.id,{assignee:v})}/></td><td><DateCell value={t.start} onCommit={v=>setStart(t,v)}/></td>
          {hv&&<td><Cell type="time" step={1800} value={T0(t.startTime)} onCommit={v=>{if(/^\d\d:\d\d$/.test(v))setTime(t,v)}}/></td>}
          <td>{t.segs&&t.segs.length?<span title="Edit the parts under Details">{fmtLen(n.work)} <small>{t.segs.length} parts</small></span>:<Cell aria-label="Length" value={fmtLen(durH(t))} onCommit={v=>{const h=parseLen(v,hv?'h':'d');if(h==null){hpfAlert('Length should look like 3d (days), 4h (hours) or 90m (minutes).');return}set(t.id,{dh:h,days:h/24})}}/>}</td>
          <td><Cell type="number" min="0" max="100" value={t.pct} onCommit={v=>set(t.id,{pct:v})}/></td><td><select value={t.status} onChange={e=>set(t.id,{status:e.target.value,pct:e.target.value==='Complete'?100:t.pct})}>{TASK_STATUS.map(x=><option key={x}>{x}</option>)}</select></td>
          <td>{P.cyc?'—':taskCrit(t,n)?<b className="balance">Critical</b>:slack(n.float)}</td>{bl.length>0&&<td>{bv==null?'—':`${bv>0?'+':''}${hv?+bv.toFixed(1)+' h':+(bv/24).toFixed(1)+' d'}`}</td>}
          <td><button className="text" onClick={()=>setSel(sel===t.id?'':t.id)}>Details</button><button className="text danger" onClick={()=>del(t)}>×</button></td></tr>})}</tbody></table>}</div>
      </div>
      <div className="glegend"><span><i style={{background:'#8a97a8'}}/>Not started</span><span><i style={{background:'var(--c0)'}}/>In progress</span><span><i style={{background:'#2e9e5b'}}/>Complete</span><span><i style={{background:'#d64545'}}/>Blocked</span><span><i className="ol"/>Critical path</span><span><i className="dash"/>Split over days</span><span><i className="now"/>Today</span></div>
      <p className="caption">Click a bar or a row to open its details, where you can rename it, set its length and owner, and link it to other tasks. Drag a bar to move it, or its right edge to change the length. Drag the ⠿ handle on a row to reorder phases and tasks, or drop a task onto another phase to move it there. PDF and print preview always show the chart trimmed to the project's actual date range, with every day in between (weekends and idle days included).</p>
      {hv&&<p className="caption">Hour view shows up to 3 weeks from the earliest task in 30-minute segments. Drag a bar to move it, or its right edge to change the length, in 30-minute steps. Open a task's Details to split it over several days.</p>}
      {rows.length>0&&<><div className="gsec">Gantt chart</div><div className="gr" ref={gr}><svg width={W} height={H}>
        {weekends.map(wh=><rect key={'we'+wh} x={X(wh)} y={0} width={X(wh+24)-X(wh)} height={H} fill="var(--line)" fillOpacity={0.35}/>)}
        {ticks.map(k=><g key={k.h}><line x1={X(k.h)} x2={X(k.h)} y1={hv?(k.day?4:k.half?HD:HD-10):HD} y2={H} stroke={k.day?'var(--line2)':'var(--line)'} strokeDasharray={k.half?'2 3':undefined}/>{k.day&&<text x={X(k.h)+3} y={15} fontSize={13}>{k.day}</text>}<text x={X(k.h)+2} y={hv?HD-12:HD-20} fontSize={13}>{k.l}</text></g>)}
        <line x1={0} x2={W} y1={HD} y2={HD} stroke="var(--line2)"/>{rows.map((t,i)=><line key={t.id} x1={0} x2={W} y1={Y(i)+RH} y2={Y(i)+RH} stroke="var(--line)"/>)}
        {rows.map((t,i)=>sel===t.id&&<rect key={'s'+t.id} x={0} y={Y(i)} width={W} height={RH} fill="rgba(255,89,16,.09)"/>)}
        <line x1={X(nowH)} x2={X(nowH)} y1={hv?4:HD-10} y2={H} stroke="#FF5910" strokeDasharray="4 3"/>
        {rows.flatMap(t=>{const n=P.by[t.id];return t.phase?[]:(t.deps||[]).filter(d=>idx[d.id]!==undefined).map(d=>{const q=P.by[d.id],a=geo(q),b=geo(n),fs=d.type==='FS'||d.type==='FF'||!d.type,x1=X(fs?a.ef:a.es),x2=X(d.type==='FF'||d.type==='SF'?b.ef:b.es),y1=Y(idx[d.id])+RH/2,y2=Y(idx[t.id])+RH/2;return <g key={t.id+d.id}><path d={`M${x1} ${y1}H${x1+8}V${y2}H${x2}`} fill="none" stroke="var(--muted)" strokeWidth="1.2"/><polygon points={`${x2},${y2} ${x2-5},${y2-3} ${x2-5},${y2+3}`} fill="var(--muted)"/></g>})})}
        {rows.map((t,i)=>{if(t.phase){const ch=kids(t.id).map(c=>P.by[c.id]).filter(Boolean).map(geo);if(!ch.length)return null;const a=Math.min(...ch.map(c=>c.es)),b=Math.max(...ch.map(c=>c.ef));return <rect key={t.id} x={X(a)} y={Y(i)+(RH-BH/2)/2} width={Math.max(4,(b-a)*pph)} height={BH/2} fill={t.color||'var(--ink)'} rx="2" onMouseEnter={e=>tipOn(e,t.name)} onMouseMove={tipMove} onMouseLeave={tipOff}/>}
          const n=P.by[t.id],g=geo(n),y=Y(i)+(RH-BH)/2,isMs=t.ms||g.dur===0,sorted=[...g.segs].sort((p1,p2)=>p1.es-p2.es),lastK=sorted.reduce((mm,sg2,k)=>sg2.es+sg2.dur>sorted[mm].es+sorted[mm].dur?k:mm,0),isCrit=taskCrit(t,n);
          let rem=n.work*Math.min(100,+t.pct||0)/100;
          return <g key={t.id}>{base&&t.baseline&&<rect x={X(bS(t))} y={Y(i)+RH-6} width={Math.max(3,durH(t.baseline)*pph)} height={3} fill="#8a97a8"/>}
            {isMs?<polygon className="gbar" data-id={t.id} points={`${X(g.es)},${y+BH/2} ${X(g.es)+BH/2},${y} ${X(g.es)+BH},${y+BH/2} ${X(g.es)+BH/2},${y+BH}`} fill={color(t)} onMouseDown={e=>startDrag(e,t,n,'move')} onMouseEnter={e=>tipOn(e,t.name)} onMouseMove={tipMove} onMouseLeave={tipOff}/>:<>
              {sorted.slice(1).map((s2,k)=>{const s1=sorted[k];return <line key={'c'+k} x1={X(s1.es+s1.dur)} x2={X(s2.es)} y1={y+BH/2} y2={y+BH/2} stroke={color(t)} strokeDasharray="3 3" strokeWidth="2"/>})}
              {sorted.map((sg2,k)=>{const w=Math.max(4,sg2.dur*pph),fill=Math.min(rem,sg2.dur);rem=Math.max(0,rem-fill);
                return <g key={k}><rect className="gbar" data-id={t.id} x={X(sg2.es)} y={y} width={w} height={BH} rx="3" fill={color(t)} stroke={n.conflict?'#d64545':isCrit&&!P.cyc?'#FF5910':late(n)?'#d64545':'none'} strokeDasharray={n.conflict?'4 2':undefined} strokeWidth={n.conflict?'2.5':'1.5'} style={{cursor:'grab'}} onMouseDown={e=>startDrag(e,t,n,'move')} onMouseEnter={e=>tipOn(e,n.conflict?`${t.name} — starts before its predecessor allows`:t.name)} onMouseMove={tipMove} onMouseLeave={tipOff}/>
                  {fill>0&&<rect x={X(sg2.es)} y={y+BH*0.68} width={fill*pph} height={Math.max(3,BH*0.3)} fill="rgba(0,0,0,.35)" pointerEvents="none"/>}
                  {k===lastK&&<rect className="ghandle" data-id={t.id} x={X(sg2.es)+w-6} y={y} width={6} height={BH} fill="rgba(0,0,0,.25)" style={{cursor:'ew-resize'}} onMouseDown={e=>{e.stopPropagation();startDrag(e,t,n,'resize')}}/>}</g>})}</>}
            <text x={X(g.ef)+(isMs?BH+4:8)} y={y+BH-4} fontSize={12}>{t.name}</text></g>})}
      </svg></div></>}
    </div>
    {sT&&!sT.phase&&<section className="card chartCard" ref={detRef}><div className="bar"><div><p>TASK DETAILS</p><h2>{sT.name}</h2></div><div className="actions"><button onClick={()=>set(sT.id,{status:'Complete',pct:100})}>✓ Mark complete</button><button onClick={()=>setSel('')}>Close</button></div></div>
      <div className="form4"><Field label="Task name"><Cell value={sT.name} onCommit={v=>set(sT.id,{name:v})}/></Field><Field label="Owner"><Cell value={sT.assignee} onCommit={v=>set(sT.id,{assignee:v})}/></Field><Field label="Status"><select value={sT.status} onChange={e=>set(sT.id,{status:e.target.value,pct:e.target.value==='Complete'?100:sT.pct})}>{TASK_STATUS.map(x=><option key={x}>{x}</option>)}</select></Field><Field label={`Percent complete: ${+sT.pct||0}%`}><input type="range" min="0" max="100" step="5" value={+sT.pct||0} onChange={e=>{const v=+e.target.value;set(sT.id,{pct:v,status:v>=100?'Complete':(sT.status==='Not Started'&&v>0?'In Progress':sT.status)})}}/></Field></div>
      <div className="form4"><Field label="Phase"><select value={sT.parentId||''} onChange={e=>set(sT.id,{parentId:e.target.value})}><option value="">None</option>{phases.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field><Field label="Estimated labor hours"><Cell type="number" value={sT.hours} onCommit={v=>set(sT.id,{hours:v})}/></Field><Field label="Length (3d, 4h, 90m)"><Cell value={fmtLen(durH(sT))} onCommit={v=>{const h=parseLen(v,'d');if(h==null){hpfAlert('Length should look like 3d (days), 4h (hours) or 90m (minutes).');return}set(sT.id,{dh:h,days:h/24})}}/></Field><Field label="Critical path marker"><select value={sT.critOverride===true?'yes':sT.critOverride===false?'no':'auto'} onChange={e=>set(sT.id,{critOverride:e.target.value==='auto'?null:e.target.value==='yes'})}><option value="auto">Automatic (calculated)</option><option value="yes">Always show as critical</option><option value="no">Never show as critical</option></select></Field><label className="check"><input type="checkbox" checked={!!sT.ms} onChange={e=>set(sT.id,{ms:e.target.checked,days:e.target.checked?0:sT.days,dh:null})}/>This is a milestone</label></div>
      <Field label="Notes"><Cell as="textarea" value={sT.notes} onCommit={v=>set(sT.id,{notes:v})}/></Field>
      {!sT.ms&&(()=>{const sg=segsList(sT),tot=sg.reduce((a,g)=>a+(+g.dh||0),0);return <><h3>Split over days</h3><p className="caption">Do the work in separate parts on different days, scheduled in 30-minute steps. Total work: <b>{+tot.toFixed(2)} h</b>{sT.segs&&sT.segs.length>1?` in ${sT.segs.length} parts`:' in one block'}.</p>
        <table><thead><tr><th>Part</th><th>Date</th><th>Start time</th><th>Hours</th><th></th></tr></thead><tbody>{sg.map((g,i)=><tr key={i}><td>{i+1}</td><td style={{width:150}}><DateCell value={g.start} onCommit={v=>saveSegs(sT,sg.map((x,k)=>k===i?{...x,start:v}:x))}/></td><td style={{width:130}}><Cell type="time" step={1800} value={g.time} onCommit={v=>{if(/^\d\d:\d\d$/.test(v))saveSegs(sT,sg.map((x,k)=>k===i?{...x,time:v}:x))}}/></td><td style={{width:120}}><Cell type="number" min="0.5" step="0.5" value={g.dh} onCommit={v=>saveSegs(sT,sg.map((x,k)=>k===i?{...x,dh:Math.max(0.5,+v||0.5)}:x))}/></td><td>{sg.length>1&&<button className="remove" onClick={()=>saveSegs(sT,sg.filter((_,k)=>k!==i))}>×</button>}</td></tr>)}</tbody></table>
        <div className="adds"><button onClick={()=>addPart(sT,sg)}>+ Add a part</button><span className="caption" style={{margin:0}}>Split evenly over</span><input type="number" min="2" max="14" style={{width:70}} value={splitN} onChange={e=>setSplitN(e.target.value)}/><span className="caption" style={{margin:0}}>working days</span><button className="orange" onClick={()=>splitEven(sT,sg,Math.max(2,Math.min(14,Math.round(+splitN)||2)))}>Split</button>{sg.length>1&&<button onClick={()=>saveSegs(sT,[{start:sg[0].start,time:sg[0].time,dh:tot}])}>Join back into one block</button>}</div></>})()}
      <h3>Starts after (predecessors)</h3>{(sT.deps||[]).length>0?<table><tbody>{(sT.deps||[]).map((d,i)=><tr key={d.id}><td><b>{ts.find(x=>x.id===d.id)?.name||'(deleted)'}</b></td><td style={{width:320}}><select value={d.type||'FS'} onChange={e=>setDeps(sT,sT.deps.map((x,n)=>n===i?{...x,type:e.target.value}:x))}>{DEP_TYPES.map(x=><option key={x} value={x}>{DEP_LABEL[x]}</option>)}</select></td><td style={{width:170}}><Cell type="number" step="0.125" placeholder="Wait (days)" title="Days to wait after the task above (0.25 = 6 hours, negative = overlap)" value={d.lag||0} onCommit={v=>setDeps(sT,sT.deps.map((x,n)=>n===i?{...x,lag:v}:x))}/></td><td><button className="remove" onClick={()=>setDeps(sT,sT.deps.filter((_,n)=>n!==i))}>×</button></td></tr>)}</tbody></table>:<p className="caption">This task can start any time. Pick a task below if it has to wait for another one.</p>}
      <Field label="Add a task that must come first (it will start after that task finishes; change the link above if needed)"><select value="" onChange={e=>{if(e.target.value)setDeps(sT,[...(sT.deps||[]),{id:e.target.value,type:'FS',lag:0}])}}><option value="">Choose a task…</option>{ts.filter(x=>!x.phase&&x.id!==sT.id&&!(sT.deps||[]).some(d=>d.id===x.id)).map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></Field></section>}
    {gp&&<PrintShell title={`Gantt · ${p.name}`} land onClose={()=>setGp(null)} capture={gp==='pdf'?{name:`Gantt ${p.name} (${zoom})`,client:p.name,done:f=>hpfAlert(f?`Saved to ${f}`:'Opened the print dialog.')}:null}><GanttSheet p={p} rows={rows} P={P} nowH={nowH} zoom={zoom}/></PrintShell>}
    {gtip&&<div className="gtip" style={{left:gtip.x+14,top:gtip.y+14}}>{gtip.text}</div>}</>;
}
const MGPAL=['#0038A8','#D94A0B','#2e9e5b','#7a2f9e','#c0392b','#0f8a8a','#8a5a00','#4a4a8a','#1f7a3d','#a8325a'];
function MasterGantt({data}){
  const{projects,tasks:allTasks}=data;
  const withTasks=projects.filter(p=>allTasks.some(t=>t.projectId===p.id));
  const[hidden,setHidden]=useState({}),[zoom,setZoom]=useState('week'),[tip,setTip]=useState(null),[gp,setGp]=useState(null);
  const gr=useRef(null);
  const tipOn=(e,text)=>setTip({x:e.clientX,y:e.clientY,text}),tipMove=e=>setTip(tp=>tp?{...tp,x:e.clientX,y:e.clientY}:tp),tipOff=()=>setTip(null);
  const pph={hour:40,day:40/24,week:16/24,month:5/24,quarter:2/24}[zoom],hv=zoom==='hour';
  const colOf=p=>MGPAL[withTasks.findIndex(x=>x.id===p.id)%MGPAL.length];
  const visible=withTasks.filter(p=>!hidden[p.id]);
  const shop=shopOf(data.company);
  const groups=visible.map(p=>{
    const ts=allTasks.filter(t=>t.projectId===p.id),P=plan(ts,shop);
    return{p,ts,P,col:colOf(p)};
  }).filter(g=>Object.keys(g.P.by).length||g.ts.some(t=>t.phase));
  const nw=new Date(),nowH=dnum(today())*24+nw.getHours()+nw.getMinutes()/60;
  // Rows are keyed by task/phase NAME, not by project: when two projects have a task
  // (or phase) with the same name, both land on the SAME row, overlaid and each colored
  // by its own project — so a double-booked name/person shows up as overlapping bars on
  // one line instead of two separate lines stacked one after the other.
  const rowsOf=g=>{const ordMap=new Map(g.ts.map((t,i)=>[t.id,t.ord??i])),byOrd=(a,b)=>ordMap.get(a.id)-ordMap.get(b.id);
    const phases=g.ts.filter(t=>t.phase).sort(byOrd),loose=g.ts.filter(t=>!t.phase&&!phases.some(x=>x.id===t.parentId)).sort(byOrd),kids=id=>g.ts.filter(t=>t.parentId===id).sort(byOrd);
    const top=[...phases,...loose].sort(byOrd);return top.flatMap(x=>x.phase?[x,...kids(x.id)]:[x])};
  const items=[];
  groups.forEach(g=>{rowsOf(g).forEach(t=>{
    if(t.phase){const ch=g.ts.filter(c=>c.parentId===t.id).map(c=>g.P.by[c.id]).filter(Boolean);if(!ch.length)return;items.push({kind:'phase',g,t,a:Math.min(...ch.map(c=>c.es)),b:Math.max(...ch.map(c=>c.ef))})}
    else{const n=g.P.by[t.id];if(!n)return;items.push({kind:'leaf',g,t,n})}
  })});
  const rowNames=[],byRow=new Map();
  items.forEach(it=>{const key=(it.t.name||'').trim()||'(unnamed)';if(!byRow.has(key)){byRow.set(key,[]);rowNames.push(key)}byRow.get(key).push(it)});
  const rowDefs=rowNames.map(name=>({name,items:byRow.get(name)}));
  const rowIdxOf={};rowDefs.forEach((rd,i)=>{rd.items.forEach(it=>{rowIdxOf[it.g.p.id+it.t.id]=i})});
  const spans=[...items.filter(it=>it.kind==='leaf').map(it=>({es:it.n.es,ef:it.n.ef})),...items.filter(it=>it.kind==='phase').map(it=>({es:it.a,ef:it.b}))];
  const fit=()=>{if(!spans.length)return;const sp=(Math.max(nowH,...spans.map(s=>s.ef))-Math.min(nowH,...spans.map(s=>s.es)))/24,z=sp<=21?'day':sp<=140?'week':sp<=700?'month':'quarter';setZoom(z);setTimeout(()=>{if(gr.current)gr.current.scrollLeft=0},60)};
  const toggle=id=>setHidden(h=>({...h,[id]:!h[id]}));
  const late=n=>n.t.status!=='Complete'&&n.ef<nowH;
  const RH=34,BH=18,HD=40;
  let minH,maxH,W=200,H=HD,X=h=>0;
  if(spans.length){
    if(hv){minH=Math.floor(Math.min(nowH,...spans.map(s=>s.es))/24)*24;maxH=Math.min(Math.max(nowH+24,...spans.map(s=>s.ef))+6,minH+24*21)}
    else{minH=Math.floor((Math.min(nowH,...spans.map(s=>s.es))-72)/24)*24;maxH=Math.max(nowH+14*24,...spans.map(s=>s.ef))+240}
    W=Math.max(200,(maxH-minH)*pph);H=HD+rowDefs.length*RH;
    X=h=>(h-minH)*pph;
  }
  const ticks=[];if(spans.length){if(hv){for(let h=minH;h<=maxH;h+=0.5){const hr=h%24,dt=new Date(h*36e5),whole=Number.isInteger(h);ticks.push({h,l:whole?String(hr):'',half:!whole,day:hr===0?`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`:''})}}
  else for(let d=Math.floor(minH/24);d<=Math.ceil(maxH/24);d++){const dt=new Date(d*864e5),dy=dt.getUTCDate();if(zoom==='day')ticks.push({h:d*24,l:dy});else if(zoom==='week'&&dt.getUTCDay()===1)ticks.push({h:d*24,l:`${MON[dt.getUTCMonth()]} ${dy}`});else if(zoom==='month'&&dy===1)ticks.push({h:d*24,l:`${MON[dt.getUTCMonth()]} '${String(dt.getUTCFullYear()).slice(2)}`});else if(zoom==='quarter'&&dy===1&&dt.getUTCMonth()%3===0)ticks.push({h:d*24,l:`Q${dt.getUTCMonth()/3+1} ${dt.getUTCFullYear()}`})}}
  const weekends=[];if(spans.length)for(let d=Math.floor(minH/24);d<=Math.ceil(maxH/24);d++){const dw=new Date(d*864e5).getUTCDay();if(dw===0||dw===6)weekends.push(d*24)}
  return <div className="gantt">
    <div className="gctl" style={{borderBottom:'1px solid var(--line)'}}>
      <div className="mgtoggle">{withTasks.length?withTasks.map((p,i)=><label key={p.id} className="check"><input type="checkbox" checked={!hidden[p.id]} onChange={()=>toggle(p.id)}/><i className="swatch" style={{background:MGPAL[i%MGPAL.length]}}/>{p.name}</label>):<span className="caption" style={{margin:0}}>No projects have tasks yet.</span>}</div>
      <div className="adds"><div className="seg" role="group" aria-label="Chart scale">{[['day','Day'],['week','Week'],['month','Month'],['quarter','Quarter']].map(([z,l])=><button key={z} className={zoom===z?'on':''} aria-pressed={zoom===z} onClick={()=>setZoom(z)}>{l}</button>)}</div></div>
      <div className="adds"><button className={zoom==='hour'?'on':''} aria-pressed={zoom==='hour'} onClick={()=>setZoom('hour')}>Hour</button></div>
      <div className="adds"><button onClick={()=>{if(gr.current)gr.current.scrollLeft=Math.max(0,X(nowH)-140)}} title="Scroll the chart to today">Today</button><button onClick={fit} title="Pick the scale that shows every visible project">Fit all</button></div>
      <div className="adds"><button onClick={()=>setGp('preview')}>Print preview</button><button onClick={()=>setGp('pdf')}>Save PDF</button></div>
    </div>
    <div className="glegend">{withTasks.map((p,i)=><span key={p.id}><i style={{background:MGPAL[i%MGPAL.length]}}/>{p.name}</span>)}<span><i className="ol"/>Critical path</span><span><i className="now"/>Today</span></div>
    <p className="caption">Tasks and phases with the same name are placed on the same row across every visible project, each colored by its own project — so when more than one project needs the same person or activity at the same time, their bars overlap right on that row instead of sitting on separate lines.</p>
    {rowDefs.length>0&&<><div className="gsec">Gantt chart</div><div style={{display:'flex',alignItems:'flex-start'}}>
      <div style={{flex:'none',width:150,borderRight:'1px solid var(--line)',background:'var(--bg)'}}>
        <div style={{height:HD,borderBottom:'1px solid var(--line2)'}}/>
        {rowDefs.map(rd=><div key={rd.name} title={rd.name} style={{height:RH,display:'flex',alignItems:'center',padding:'0 6px',fontSize:12,fontWeight:700,color:'var(--ink)',whiteSpace:'nowrap',overflow:'hidden',textOverflow:'ellipsis',borderBottom:'1px solid var(--line)',boxSizing:'border-box'}}>{rd.name}</div>)}
      </div>
      <div className="gr" ref={gr} style={{flex:1}}><svg width={W} height={H}>
      {weekends.map(wh=><rect key={'we'+wh} x={X(wh)} y={0} width={X(wh+24)-X(wh)} height={H} fill="var(--line)" fillOpacity={0.35}/>)}
      {ticks.map(k=><g key={k.h}><line x1={X(k.h)} x2={X(k.h)} y1={hv?(k.day?4:k.half?HD:HD-10):HD} y2={H} stroke={k.day?'var(--line2)':'var(--line)'} strokeDasharray={k.half?'2 3':undefined}/>{k.day&&<text x={X(k.h)+3} y={15} fontSize={13}>{k.day}</text>}<text x={X(k.h)+2} y={hv?HD-12:HD-20} fontSize={13}>{k.l}</text></g>)}
      <line x1={0} x2={W} y1={HD} y2={HD} stroke="var(--line2)"/>
      {rowDefs.map((rd,i)=><line key={'rl'+i} x1={0} x2={W} y1={HD+(i+1)*RH} y2={HD+(i+1)*RH} stroke="var(--line)"/>)}
      <line x1={X(nowH)} x2={X(nowH)} y1={hv?4:HD-10} y2={H} stroke="#FF5910" strokeDasharray="4 3"/>
      {groups.flatMap(g=>Object.values(g.P.by).flatMap(n=>{const t=n.t;if(t.phase)return[];return(t.deps||[]).filter(d=>rowIdxOf[g.p.id+d.id]!==undefined).map(d=>{const q=g.P.by[d.id],tKey=g.p.id+t.id,qKey=g.p.id+d.id,fs=d.type==='FS'||d.type==='FF'||!d.type,x1=X(fs?q.ef:q.es),x2=X(d.type==='FF'||d.type==='SF'?n.ef:n.es),y1=HD+rowIdxOf[qKey]*RH+RH/2,y2=HD+rowIdxOf[tKey]*RH+RH/2;return<g key={g.p.id+t.id+d.id}><path d={`M${x1} ${y1}H${x1+8}V${y2}H${x2}`} fill="none" stroke="var(--muted)" strokeWidth="1.2"/><polygon points={`${x2},${y2} ${x2-5},${y2-3} ${x2-5},${y2+3}`} fill="var(--muted)"/></g>})}))}
      {rowDefs.map((rd,i)=>{const y=HD+i*RH;return rd.items.map(it=>{
        if(it.kind==='phase')return <rect key={it.g.p.id+it.t.id} x={X(it.a)} y={y+(RH-BH/2)/2} width={Math.max(4,(it.b-it.a)*pph)} height={BH/2} fill={it.g.col} fillOpacity={0.82} rx="2" onMouseEnter={e=>tipOn(e,`${it.t.name} (${it.g.p.name})`)} onMouseMove={tipMove} onMouseLeave={tipOff}/>;
        const{g,t,n}=it,isMs=t.ms||n.dur===0,by0=y+(RH-BH)/2,isCrit=taskCrit(t,n);
        if(isMs)return <polygon key={g.p.id+t.id} points={`${X(n.es)},${by0+BH/2} ${X(n.es)+BH/2},${by0} ${X(n.es)+BH},${by0+BH/2} ${X(n.es)+BH/2},${by0+BH}`} fill={g.col} fillOpacity={0.9} onMouseEnter={e=>tipOn(e,`${t.name} (${g.p.name})`)} onMouseMove={tipMove} onMouseLeave={tipOff}/>;
        const sorted=[...n.segs].sort((p1,p2)=>p1.es-p2.es);
        return <g key={g.p.id+t.id}>
          {sorted.slice(1).map((s2,k)=>{const s1=sorted[k];return <line key={'c'+k} x1={X(s1.es+s1.dur)} x2={X(s2.es)} y1={by0+BH/2} y2={by0+BH/2} stroke={g.col} strokeDasharray="3 3" strokeWidth="2"/>})}
          {sorted.map((sg2,k)=><rect key={k} x={X(sg2.es)} y={by0} width={Math.max(4,sg2.dur*pph)} height={BH} rx="3" fill={g.col} fillOpacity={0.82} stroke={n.conflict?'#d64545':isCrit&&!g.P.cyc?'#FF5910':late(n)?'#d64545':'none'} strokeDasharray={n.conflict?'4 2':undefined} strokeWidth={n.conflict?'2.5':'1.5'} onMouseEnter={e=>tipOn(e,`${t.name} (${g.p.name})${n.conflict?' — starts before its predecessor allows':''}`)} onMouseMove={tipMove} onMouseLeave={tipOff}/>)}
        </g>})})}
    </svg></div></div></>}
    {tip&&<div className="gtip" style={{left:tip.x+14,top:tip.y+14}}>{tip.text}</div>}
    {gp&&<PrintShell title="Gantt · All Projects" land onClose={()=>setGp(null)} capture={gp==='pdf'?{name:`Gantt All Projects (${zoom})`,client:'All Projects',done:f=>hpfAlert(f?`Saved to ${f}`:'Opened the print dialog.')}:null}><MasterGanttSheet rowDefs={rowDefs} nowH={nowH} zoom={zoom} legend={groups.map(g=>({name:g.p.name,col:g.col}))}/></PrintShell>}
  </div>;
}
function MasterGanttSheet({rowDefs,nowH,zoom,legend}){
  // Mirrors GanttSheet's letter-landscape pagination (see its comments), but rows are
  // task/phase NAMES that can hold several overlaid bars (one per project), colored
  // per-project the same way the on-screen chart does.
  const LBL=190,CW=780,HDR=44;
  const allItems=rowDefs.flatMap(rd=>rd.items),esOf=it=>it.kind==='phase'?it.a:it.n.es,efOf=it=>it.kind==='phase'?it.b:it.n.ef;
  const lo=allItems.length?Math.min(...allItems.map(esOf)):nowH,hi=allItems.length?Math.max(...allItems.map(efOf)):nowH+24;
  const d0=Math.floor(lo/24),d1=Math.max(d0+1,Math.ceil(hi/24)),totH=(d1-d0)*24;
  const pph=CW/totH,X=h=>LBL+(h-d0*24)*pph;
  const MINRH=16,PAGEH=730,rowsAvail=PAGEH-HDR,maxPerPage=Math.max(1,Math.floor(rowsAvail/MINRH));
  let RH,PER;
  if(rowDefs.length<=maxPerPage){RH=rowDefs.length?Math.max(MINRH,Math.min(24,Math.floor(rowsAvail/rowDefs.length))):24;PER=Math.max(1,rowDefs.length)}
  else{RH=MINRH;PER=maxPerPage}
  const chunks=[];for(let i=0;i<rowDefs.length;i+=PER)chunks.push(rowDefs.slice(i,i+PER));
  if(!chunks.length)chunks.push([]);
  const total=chunks.length,range=`${fromH(d0*24).date} to ${fromH(d1*24-1).date}`;
  const fine=zoom==='hour'||zoom==='day'||zoom==='week',days=[];if(fine)for(let d=d0;d<d1;d++)days.push(d);
  const fineNum=24*pph>=12&&zoom!=='week';
  const major=[];
  if(zoom==='hour'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`})}}
  else if(zoom==='day'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDate()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCFullYear()}`})}}
  else if(zoom==='week'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDay()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`,minor:true})}}
  else if(zoom==='month'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDate()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCFullYear()}`})}}
  else{for(let d=d0;d<d1;d++){const dt=new Date(d*864e5),mo=dt.getUTCMonth();if((mo%3===0&&dt.getUTCDate()===1)||d===d0)major.push({h:d*24,label:`Q${Math.floor(mo/3)+1} ${dt.getUTCFullYear()}`})}}
  let k=-1;
  return <>{chunks.map(ch=>{k++;const kk=k,H=HDR+ch.length*RH;
    return <div key={kk} className="ppv-page gpage"><div className="gpagewrap" style={{width:LBL+CW}}><div className="ghead"><b>All Projects</b> Project Schedule: {zoom}{total>1?', rows continued':''}<span>{total>1?`Page ${kk+1} of ${total} · `:''}{range}</span></div>
      <svg width={LBL+CW} height={H} fontFamily="Segoe UI,Arial,sans-serif" fontSize="10"><defs><clipPath id={'mgc'+kk}><rect x={LBL} y={HDR} width={CW} height={H-HDR}/></clipPath></defs>
        <rect x={0} y={0} width={LBL+CW} height={HDR} fill="#eef2f5"/><text x={6} y={26} fontWeight="700" fontSize="11" fill="#000">Task</text>
        {fine&&days.map(d=>{const dt=new Date(d*864e5),wk=dt.getUTCDay()===0||dt.getUTCDay()===6;return <g key={d}>{wk&&<rect x={X(d*24)} y={HDR} width={24*pph} height={H-HDR} fill="#f3f4f6"/>}<line x1={X(d*24)} x2={X(d*24)} y1={24} y2={H} stroke="#e4e8eb"/>{fineNum&&<text x={X(d*24)+2} y={38} fill="#000">{dt.getUTCDate()}</text>}</g>})}
        {major.map((m,i)=><g key={'m'+i}><line x1={X(m.h)} x2={X(m.h)} y1={4} y2={H} stroke="#9aa5b1" strokeWidth={m.minor?1:1.3}/><text x={X(m.h)+3} y={16} fontWeight="700" fontSize={m.minor?10:11} fill="#000">{m.label}</text></g>)}
        <line x1={0} x2={LBL+CW} y1={HDR} y2={HDR} stroke="#9aa5b1"/>
        {ch.map((rd,i)=><g key={rd.name}><rect x={0} y={HDR+i*RH} width={LBL+CW} height={RH} fill={i%2?'#fafbfc':'#fff'}/><text x={16} y={HDR+i*RH+RH-RH/3} fontSize={Math.max(8,Math.min(11,RH-5))} fontWeight={700} fill="#000">{(rd.name||'').slice(0,32)}</text></g>)}
        <line x1={LBL} x2={LBL} y1={0} y2={H} stroke="#9aa5b1"/>
        <g clipPath={`url(#mgc${kk})`}>
          {nowH>=d0*24&&nowH<=d1*24&&<line x1={X(nowH)} x2={X(nowH)} y1={HDR} y2={H} stroke="#FF5910" strokeDasharray="4 3"/>}
          {ch.map((rd,i)=>{const y=HDR+i*RH,bh=Math.max(6,RH-10),by0=y+(RH-bh)/2;
            return rd.items.map(it=>{
              if(it.kind==='phase')return <rect key={it.g.p.id+it.t.id} x={X(it.a)} y={by0+Math.max(2,bh/6)} width={Math.max(3,(it.b-it.a)*pph)} height={Math.max(3,bh*0.6)} fill={it.g.col}/>;
              const{g,t,n}=it,isMs=t.ms||n.dur===0,sorted=[...n.segs].sort((p1,p2)=>p1.es-p2.es),late=t.status!=='Complete'&&n.ef<nowH;
              if(isMs)return <polygon key={g.p.id+t.id} points={`${X(n.es)},${by0+bh/2} ${X(n.es)+bh/2},${by0} ${X(n.es)+bh},${by0+bh/2} ${X(n.es)+bh/2},${by0+bh}`} fill={g.col}/>;
              return <g key={g.p.id+t.id}>
                {sorted.slice(1).map((s2,k2)=><line key={'l'+k2} x1={X(sorted[k2].es+sorted[k2].dur)} x2={X(s2.es)} y1={by0+bh/2} y2={by0+bh/2} stroke={g.col} strokeDasharray="3 3"/>)}
                {sorted.map((sg2,k2)=><rect key={k2} x={X(sg2.es)} y={by0} width={Math.max(3,sg2.dur*pph)} height={bh} rx="2" fill={g.col} stroke={taskCrit(t,n)&&!g.P.cyc?'#FF5910':late?'#d64545':'none'} strokeWidth="1.5"/>)}
              </g>;
            })})}
        </g></svg>
      <div className="gfoot">Orange outline = critical path · red outline = late · dashed orange line = today{fine?' · shaded columns = weekends':''} · dashed link = task split over days
        <div style={{marginTop:3}}>{legend.map(l=><span key={l.name} style={{marginRight:12}}><i style={{display:'inline-block',width:8,height:8,marginRight:4,background:l.col,verticalAlign:'middle'}}/>{l.name}</span>)}</div></div></div></div>})}</>;
}
function Receivables({inv}){
  const[cap,setCap]=useState(200);
  const rows=inv.filter(d=>sum(d).balance>0).sort((a,b)=>daysOver(b)-daysOver(a));
  const bucket=(lo,hi)=>rows.filter(d=>{const n=daysOver(d);return n>=lo&&n<=hi}).reduce((a,d)=>a+sum(d).balance,0);
  return <><section className="metrics"><Metric value={money(bucket(-1e9,0))} label="Current (not yet due)"/><Metric value={money(bucket(1,30))} label="1–30 days overdue"/><Metric value={money(bucket(31,60))} label="31–60 days overdue"/><Metric value={money(bucket(61,1e9))} label="Over 60 days overdue"/></section>
    <section className="panel"><h2>Outstanding Receivables</h2><p className="caption">All invoices with a balance. An invoice with no due date counts as due 30 days after its invoice date.</p>
    <table><thead><tr><th>Invoice</th><th>Customer</th><th>Date</th><th>Due</th><th>Total</th><th>Paid</th><th>Balance due</th><th>Overdue</th></tr></thead><tbody>
      {rows.slice(0,cap).map(d=>{const t=sum(d);return <tr key={d.id} className={isOver(d)?'owed':''}><td>#{d.number}</td><td>{d.customer.name||'—'}</td><td>{fd(d.date)}</td><td>{fd(d.due||addDays(d.date,30))}</td><td>{money(t.total)}</td><td>{money(t.paid)}</td><td><b className="balance">{money(t.balance)}</b></td><td>{isOver(d)?`${daysOver(d)} days`:'—'}</td></tr>})}
    </tbody></table><ShowAll n={rows.length} cap={cap} onAll={()=>setCap(1e9)}/>{!rows.length&&<div className="empty">No outstanding invoices.</div>}</section></>;
}
function OverduePanel({docs,open}){
  const B=useContext(Co),[cap,setCap]=useState(25);
  const rows=docs.filter(isOver).sort((a,b)=>daysOver(b)-daysOver(a)),soon=docs.filter(d=>d.type==='Invoice'&&sum(d).balance>0&&daysOver(d)<=0&&daysOver(d)>=-7).sort((a,b)=>daysOver(b)-daysOver(a));
  if(!rows.length&&!soon.length)return null;
  const due=d=>d.due||addDays(d.date,30);
  const remind=(d,late)=>api.mailto({to:d.customer.email||'',subject:late?`Invoice #${d.number} is past due`:`Reminder: invoice #${d.number} is due ${fd(due(d))}`,body:`Hello${d.customer.name?' '+d.customer.name:''},\n\n${late?`Invoice #${d.number} was due ${fd(due(d))} and has an open balance of ${money(sum(d).balance)}.`:`Invoice #${d.number} is due ${fd(due(d))} with a balance of ${money(sum(d).balance)}.`} Please let me know if you have any questions.\n\nThank you,\n${B.name}\n${B.phone}`});
  const row=(d,late)=><tr key={d.id} className={late?'owed':''}><td>#{d.number}</td><td>{d.customer.name||'—'}<small>{d.customer.phone?`Phone: ${d.customer.phone}`:''}</small><small>{d.customer.email?`Email: ${d.customer.email}`:''}</small></td><td>{fd(due(d))}</td><td>{late?`${daysOver(d)} days overdue`:daysOver(d)===0?'Due today':`Due in ${-daysOver(d)} day(s)`}</td><td><b className={late?'balance':''}>{money(sum(d).balance)}</b></td><td><button className="text" onClick={()=>open(d)}>Open</button><button className="text" disabled={!d.customer.email} title={d.customer.email?'':'No email on file for this customer'} onClick={()=>remind(d,late)}>Email reminder</button></td></tr>;
  const head=<thead><tr><th>Invoice</th><th>Customer</th><th>Due date</th><th>Status</th><th>Balance due</th><th></th></tr></thead>;
  return <>{rows.length>0&&<section className="panel chartCard"><h2>Overdue invoices · {rows.length} · {money(rows.reduce((a,d)=>a+sum(d).balance,0))} to collect</h2><table>{head}<tbody>{rows.slice(0,cap).map(d=>row(d,true))}</tbody></table><ShowAll n={rows.length} cap={cap} onAll={()=>setCap(1e9)}/></section>}
    {soon.length>0&&<section className="panel chartCard"><h2>Due in the next 7 days · {soon.length}</h2><table>{head}<tbody>{soon.map(d=>row(d,false))}</tbody></table></section>}</>;
}
function PrintShell({title,land:landIn=false,onClose,capture,children,html}){
  const[land,setLand]=useState(landIn),[zoom,setZoom]=useState(1);
  useEffect(()=>{document.body.classList.add('ppv-on');return()=>document.body.classList.remove('ppv-on')},[]);
  useEffect(()=>{if(capture)return;const k=e=>{if(e.key==='Escape')onClose()};window.addEventListener('keydown',k);return()=>window.removeEventListener('keydown',k)},[capture]);
  useEffect(()=>{if(!capture)return;const t=setTimeout(async()=>{let f='';try{f=await api.pdf({name:capture.name,client:capture.client})}catch{}if(capture.done)capture.done(f);onClose()},300);return()=>clearTimeout(t)},[!!capture]);
  const savePdf=async()=>{try{const f=await api.pdf({name:title,client:'Previews'});hpfAlert(f?`Saved to ${f}`:'Opened the print dialog.')}catch{hpfAlert('Could not save the PDF.')}};
  return createPortal(<div className="ppv-root"><style>{`@page{size:letter ${land?'landscape':'portrait'};margin:.4in}`}</style>
    {!capture&&<div className="ppv-bar"><b>Print preview · {title}</b><span className="grow"/><label>Orientation <select value={land?'l':'p'} onChange={e=>setLand(e.target.value==='l')}><option value="p">Portrait</option><option value="l">Landscape</option></select></label><label>Zoom <select value={zoom} onChange={e=>setZoom(+e.target.value)}>{[0.6,0.75,1,1.25].map(z=><option key={z} value={z}>{Math.round(z*100)}%</option>)}</select></label><button onClick={()=>api.print({landscape:land})}>Print</button><button className="orange" onClick={savePdf}>Save PDF</button><button onClick={onClose}>Close (Esc)</button></div>}
    <div className="ppv-scroll"><div className="ppv-pages" data-land={land?'1':'0'} style={{zoom}}>{html?<div className="ppv-page" dangerouslySetInnerHTML={{__html:html}}/>:children}</div></div></div>,document.body);
}
const GCOL=t=>t.status==='Complete'?'#2e9e5b':t.status==='Blocked'?'#d64545':t.status==='In Progress'?'#0038A8':'#8a97a8';
function GanttSheet({p,rows,P,nowH,zoom}){
  // Letter landscape, .4in page margins (set explicitly via @page in PrintShell,
  // both in the preview and the real print/PDF): ~979x739px of printable area.
  // Fill nearly all of it — just a small few-px buffer for rounding, not a big
  // deliberate margin — so the right/bottom edge lines up with the left/top edge.
  const leaf=Object.values(P.by),LBL=190,CW=780,HDR=44;
  const lo=leaf.length?Math.min(...leaf.map(n=>n.es)):nowH,hi=leaf.length?Math.max(...leaf.map(n=>n.ef)):nowH+24;
  const d0=Math.floor(lo/24),d1=Math.max(d0+1,Math.ceil(hi/24)),totH=(d1-d0)*24;
  const pph=CW/totH,X=h=>LBL+(h-d0*24)*pph;
  // Fit every row on one page by shrinking row height, but never below a size
  // that's still readable — past that, add another page instead of shrinking further.
  const MINRH=16,PAGEH=730,rowsAvail=PAGEH-HDR,maxPerPage=Math.max(1,Math.floor(rowsAvail/MINRH));
  let RH,PER;
  if(rows.length<=maxPerPage){RH=rows.length?Math.max(MINRH,Math.min(24,Math.floor(rowsAvail/rows.length))):24;PER=Math.max(1,rows.length)}
  else{RH=MINRH;PER=maxPerPage}
  const chunks=[];for(let i=0;i<rows.length;i+=PER)chunks.push(rows.slice(i,i+PER));
  if(!chunks.length)chunks.push([]);
  const total=chunks.length,range=`${fromH(d0*24).date} to ${fromH(d1*24-1).date}`;
  const fine=zoom==='hour'||zoom==='day'||zoom==='week',days=[];if(fine)for(let d=d0;d<d1;d++)days.push(d);
  const fineNum=24*pph>=12&&zoom!=='week';
  // Major gridlines/labels matched to the on-screen zoom level.
  const major=[];
  if(zoom==='hour'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`})}}
  else if(zoom==='day'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDate()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCFullYear()}`})}}
  else if(zoom==='week'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDay()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCDate()}`,minor:true})}}
  else if(zoom==='month'){for(let d=d0;d<d1;d++){const dt=new Date(d*864e5);if(dt.getUTCDate()===1||d===d0)major.push({h:d*24,label:`${MON[dt.getUTCMonth()]} ${dt.getUTCFullYear()}`})}}
  else{for(let d=d0;d<d1;d++){const dt=new Date(d*864e5),mo=dt.getUTCMonth();if((mo%3===0&&dt.getUTCDate()===1)||d===d0)major.push({h:d*24,label:`Q${Math.floor(mo/3)+1} ${dt.getUTCFullYear()}`})}}
  let k=-1;
  return <>{chunks.map(ch=>{k++;const kk=k,H=HDR+ch.length*RH,idx={};ch.forEach((t,i)=>{idx[t.id]=i});const Yr=i=>HDR+i*RH;
    return <div key={kk} className="ppv-page gpage"><div className="gpagewrap" style={{width:LBL+CW}}><div className="ghead"><b>{p.name}</b> Project Schedule: {zoom}{total>1?', rows continued':''}<span>{total>1?`Page ${kk+1} of ${total} · `:''}{range}</span></div>
      <svg width={LBL+CW} height={H} fontFamily="Segoe UI,Arial,sans-serif" fontSize="10"><defs><clipPath id={'gc'+kk}><rect x={LBL} y={HDR} width={CW} height={H-HDR}/></clipPath></defs>
        <rect x={0} y={0} width={LBL+CW} height={HDR} fill="#eef2f5"/><text x={6} y={26} fontWeight="700" fontSize="11" fill="#000">Task</text>
        {fine&&days.map(d=>{const dt=new Date(d*864e5),wk=dt.getUTCDay()===0||dt.getUTCDay()===6;return <g key={d}>{wk&&<rect x={X(d*24)} y={HDR} width={24*pph} height={H-HDR} fill="#f3f4f6"/>}<line x1={X(d*24)} x2={X(d*24)} y1={24} y2={H} stroke="#e4e8eb"/>{fineNum&&<text x={X(d*24)+2} y={38} fill="#000">{dt.getUTCDate()}</text>}</g>})}
        {major.map((m,i)=><g key={'m'+i}><line x1={X(m.h)} x2={X(m.h)} y1={4} y2={H} stroke="#9aa5b1" strokeWidth={m.minor?1:1.3}/><text x={X(m.h)+3} y={16} fontWeight="700" fontSize={m.minor?10:11} fill="#000">{m.label}</text></g>)}
        <line x1={0} x2={LBL+CW} y1={HDR} y2={HDR} stroke="#9aa5b1"/>
        {ch.map((t,i)=><g key={t.id}><rect x={0} y={Yr(i)} width={LBL+CW} height={RH} fill={i%2?'#fafbfc':'#fff'}/><text x={t.phase?6:16} y={Yr(i)+RH-RH/3} fontSize={Math.max(8,Math.min(11,RH-5))} fontWeight={t.phase?700:400} fill="#000">{(t.name||'').slice(0,t.phase?34:32)}</text></g>)}
        <line x1={LBL} x2={LBL} y1={0} y2={H} stroke="#9aa5b1"/>
        <g clipPath={`url(#gc${kk})`}>
          {nowH>=d0*24&&nowH<=d1*24&&<line x1={X(nowH)} x2={X(nowH)} y1={HDR} y2={H} stroke="#FF5910" strokeDasharray="4 3"/>}
          {ch.flatMap(t=>t.phase?[]:(t.deps||[]).filter(d=>idx[d.id]!==undefined&&P.by[d.id]&&P.by[t.id]).map(d=>{const a=P.by[d.id],b=P.by[t.id],fs=d.type==='FS'||d.type==='FF'||!d.type,x1=X(fs?a.ef:a.es),x2=X(d.type==='FF'||d.type==='SF'?b.ef:b.es),y1=Yr(idx[d.id])+RH/2,y2=Yr(idx[t.id])+RH/2;return <path key={t.id+d.id} d={`M${x1} ${y1}H${x1+6}V${y2}H${x2}`} fill="none" stroke="#6b7785" strokeWidth="1"/>}))}
          {ch.map((t,i)=>{const bh=Math.max(6,RH-10),y=Yr(i)+(RH-bh)/2;if(t.phase){const c=rows.filter(r=>r.parentId===t.id&&P.by[r.id]).map(r=>P.by[r.id]);if(!c.length)return null;const a=Math.min(...c.map(n=>n.es)),b=Math.max(...c.map(n=>n.ef));return <rect key={t.id} x={X(a)} y={y+Math.max(2,bh/3)} width={Math.max(3,(b-a)*pph)} height={Math.max(3,bh/2)} fill={t.color||'#000'}/>}
            const n=P.by[t.id];if(!n)return null;const sg=[...n.segs].sort((u,v)=>u.es-v.es),ms=t.ms||n.dur===0,late=t.status!=='Complete'&&n.ef<nowH;let rem=n.work*Math.min(100,+t.pct||0)/100;
            return <g key={t.id}>{ms?<polygon points={`${X(n.es)},${y+bh/2} ${X(n.es)+bh/2},${y} ${X(n.es)+bh},${y+bh/2} ${X(n.es)+bh/2},${y+bh}`} fill={GCOL(t)}/>:<>
              {sg.slice(1).map((s2,j)=><line key={'l'+j} x1={X(sg[j].es+sg[j].dur)} x2={X(s2.es)} y1={y+bh/2} y2={y+bh/2} stroke={GCOL(t)} strokeDasharray="3 3"/>)}
              {sg.map((g2,j)=>{const f=Math.min(rem,g2.dur);rem=Math.max(0,rem-f);return <g key={j}><rect x={X(g2.es)} y={y} width={Math.max(3,g2.dur*pph)} height={bh} rx="2" fill={GCOL(t)} stroke={taskCrit(t,n)&&!P.cyc?'#FF5910':late?'#d64545':'none'} strokeWidth="1.5"/>{f>0&&<rect x={X(g2.es)} y={y+bh*0.7} width={f*pph} height={Math.max(2,bh*0.3)} fill="rgba(0,0,0,.35)"/>}</g>})}</>}</g>})}
        </g></svg>
      <div className="gfoot">Orange outline = critical path · red outline = late · dashed orange line = today{fine?' · shaded columns = weekends':''} · dashed link = task split over days</div></div></div>})}</>;
}
function PdfButtons({name,client,to,subject,body}){
  const[msg,setMsg]=useState('');
  const run=async email=>{try{const f=await api.pdf({name,client,email,to,subject,body});setMsg(f?`Saved to ${f}`:'')}catch{setMsg('Could not save the PDF.')}};
  return <div className="actions">{msg&&<span className="caption">{msg}</span>}<button onClick={()=>window.dispatchEvent(new CustomEvent('hpf-preview',{detail:{sel:'.paper',title:name}}))}>Print preview</button><button onClick={()=>window.print()}>Print</button><button onClick={()=>run(false)}>Save PDF</button><button className="orange" onClick={()=>run(true)}>Save PDF & email</button></div>;
}
function Reports({docs,expenses,payroll,mileage,company,employees,timeEntries,workOrders,projects}){
  const[year,setYear]=useState(today().slice(0,4)),[sel,setSel]=useState('pl');
  const inY=d=>(d||'').startsWith(year);
  const months=Array.from({length:12},(_,i)=>{const m=`${year}-${String(i+1).padStart(2,'0')}`,s=monthStats(docs,expenses,m),pay=payOf(payroll,m);
    return{label:MON[i],issued:s.issued,paid:s.paid,spent:s.spent,pay,net:s.paid-s.spent-pay,tax:s.inv.reduce((a,d)=>a+sum(d).tax,0),taxPaid:docs.filter(d=>d.type==='Invoice').reduce((a,d)=>{const t=sum(d),f=t.total>0?t.tax/t.total:0;return a+(d.payments||[]).filter(q=>(q.date||'').startsWith(m)).reduce((b,q)=>b+(+q.amount||0)*f,0)},0)}});
  const T=k=>months.reduce((a,r)=>a+r[k],0);
  const invs=docs.filter(d=>d.type==='Invoice'&&inY(d.date));
  const pays=docs.filter(d=>d.type==='Invoice').flatMap(d=>(d.payments||[]).map(p=>({...p,inv:d.number,cust:d.customer.name}))).filter(p=>inY(p.date));
  const exs=expenses.filter(e=>inY(e.date)),miles=mileage.filter(x=>inY(x.date)),prs=payroll.filter(p=>inY(p.date));
  const thr=+year>=2026?2000:600,subs=group(exs.filter(e=>e.category==='Subcontractors'),e=>e.vendor||'(no vendor name)',e=>e.amount);
  const nameOf=id=>employees.find(e=>e.id===id)?.name||'Removed employee',rate=+company.mileageRate||0;
  const mTot=miles.reduce((a,x)=>a+(+x.miles||0),0),mDed=mTot*rate,setAside=Math.max(0,T('net')-mDed)*(+company.taxPct||0)/100;
  const R=[
   {id:'pl',title:'Profit & Loss',desc:'Month-by-month income, expenses, payroll and net cash for the year, with sales tax invoiced and collected.',head:['Month','Invoiced','Payments received','Expenses','Payroll (gross)','Net cash','Sales tax invoiced','Sales tax collected'],rows:months.map(r=>[r.label,r.issued,r.paid,r.spent,r.pay,r.net,r.tax,r.taxPaid]),mc:[1,2,3,4,5,6,7],sc:[1,2,3,4,5,6,7]},
   {id:'inv',title:'Invoice Register',desc:'Every invoice dated this year with subtotal, tax, total, amount paid and balance due.',head:['Invoice','Date','Client','Status','Subtotal','Tax','Total','Paid','Balance'],rows:invs.map(d=>{const t=sum(d);return['#'+d.number,fd(d.date),d.customer.name,d.status,t.sub,t.tax,t.total,t.paid,t.balance]}),mc:[4,5,6,7,8],sc:[4,5,6,7,8]},
   {id:'pay',title:'Payments Received',desc:'Each payment collected this year with date, client, invoice, method and reference.',head:['Date','Invoice','Client','Method','Reference','Amount'],rows:pays.map(p=>[fd(p.date),'#'+p.inv,p.cust,p.method,p.reference,p.amount]),mc:[5],sc:[5]},
   {id:'exp',title:'Expense Ledger',desc:'Every business expense with vendor, category, linked invoice, cost and the price billed to the customer.',head:['Date','Vendor','Category','Description','Invoice','Cost','Billed price'],rows:exs.map(e=>[fd(e.date),e.vendor,e.category,e.description,docs.find(d=>d.id===e.invoiceId)?.number||'',e.amount,e.billedToInvoice?e.billedPrice:'']),mc:[5,6],sc:[5,6]},
   {id:'tax',title:'Sales Tax Summary',desc:'Sales tax invoiced and sales tax actually collected on payments, by month. Useful for your sales tax return.',head:['Month','Tax invoiced','Tax collected'],rows:months.map(r=>[r.label,r.tax,r.taxPaid]),mc:[1,2],sc:[1,2]},
   {id:'sub',title:'Subcontractors (1099)',desc:`Vendors paid under the Subcontractors category. Paying ${money(thr).replace('.00','')} or more in ${year} normally needs a 1099-NEC ($600 through 2025, $2,000 from 2026). Confirm with your accountant.`,head:['Vendor','Total paid','1099 needed'],rows:subs.map(r=>[r.label,r.v,r.v>=thr?'Yes':'No']),mc:[1],sc:[1]},
   {id:'pr',title:'Payroll Register',desc:'Gross pay, withholding and net pay for every pay record this year.',head:['Date','Employee','Hours','Gross','Withheld','Net'],rows:prs.map(p=>[fd(p.date),nameOf(p.employeeId),p.hours||'',p.gross,p.withheld,p.net]),mc:[3,4,5],sc:[3,4,5]},
   {id:'mi',title:'Mileage Log',desc:`Business miles logged this year with the deduction at $${company.mileageRate} per mile.`,head:['Date','From','To','Purpose','Miles','Deduction'],rows:miles.map(x=>[fd(x.date),x.from,x.to,x.purpose,x.miles,(+x.miles||0)*rate]),mc:[5],sc:[4,5]},
   {id:'lab',title:'Labor Hours by Job',desc:'Every time-clock entry this year with the employee, work order or project it was charged to, hours and labor cost.',head:['Date','Employee','Job','Project','Hours','Rate','Labor cost'],rows:timeEntries.filter(t=>eh(t)>0&&inY(t.date)).map(t=>{const j=jobInfo(t,{docs,workOrders,projects,employees}),r=entryRate(t,employees);return[fd(t.date),nameOf(t.employeeId),j.label,j.project?.name||'',eh(t),r,eh(t)*r]}),mc:[5,6],sc:[4,6]},
   {id:'tp',title:'Tax Planning',desc:'Net cash, mileage deduction and a suggested amount to set aside for taxes. A planning aid only.',head:['Item','Amount'],rows:[['Net cash for the year',money(T('net'))],['Business miles',mTot.toLocaleString()],['Mileage deduction',money(mDed)],[`Suggested set-aside (${company.taxPct}% of net after mileage)`,money(setAside)]],mc:[],sc:[]}];
  const rep=R.find(r=>r.id===sel),num=(v,i,mc)=>mc.includes(i)&&v!==''?money(v):v,raw=(v,i,mc)=>mc.includes(i)&&v!==''?Number(v).toFixed(2):v;
  const tot=rep=>rep.sc.length?rep.head.map((_,i)=>i===0?'Total':rep.sc.includes(i)?rep.rows.reduce((a,r)=>a+(+r[i]||0),0):''):null;
  const exportCsv=r=>{const t=tot(r);csv(`${r.title.toLowerCase().replace(/[^a-z0-9]+/g,'-')}-${year}.csv`,[r.head,...r.rows.map(x=>x.map((v,i)=>raw(v,i,r.mc))),...(t?[t.map((v,i)=>raw(v,i,r.mc))]:[])])};
  const T2=tot(rep);
  return <><div className="bar"><div><h2>Reports</h2><p className="caption">Pick a report to view it here, or export it as a CSV file that opens in Excel.</p></div><div className="actions"><button onClick={()=>window.dispatchEvent(new CustomEvent('hpf-preview',{detail:{sel:'.rview',title:`${rep.title} ${year}`}}))}>Print preview</button><Field label="Year"><input type="number" style={{width:110}} value={year} onChange={e=>setYear(e.target.value)}/></Field></div></div>
    <div className="rcards">{R.map(r=><div key={r.id} className={'rcard'+(sel===r.id?' on':'')}><h3>{r.title}</h3><p>{r.desc}</p><div className="actions"><button onClick={()=>setSel(r.id)}>View</button><button className="orange" onClick={()=>exportCsv(r)}>Export CSV</button></div></div>)}</div>
    <section className="panel rview"><h2>{rep.title} · {year}</h2><table><thead><tr>{rep.head.map(h=><th key={h}>{h}</th>)}</tr></thead><tbody>
      {rep.rows.map((r,k)=><tr key={k}>{r.map((v,i)=><td key={i}>{num(v,i,rep.mc)}</td>)}</tr>)}
      {T2&&rep.rows.length>0&&<tr>{T2.map((v,i)=><td key={i}><b>{num(v,i,rep.mc.length?rep.mc:rep.sc)}</b></td>)}</tr>}</tbody></table>{!rep.rows.length&&<div className="empty">Nothing recorded for {year}.</div>}</section></>;
}
function PaymentHistory({inv,period}){
  const rows=inv.flatMap(d=>(d.payments||[]).map(p=>({...p,number:d.number,customer:d.customer.name}))).filter(p=>(p.date||'').startsWith(period)).sort((a,b)=>a.date<b.date?1:-1);
  return <section className="panel"><h2>Payments Received</h2>
    <table><thead><tr><th>Date</th><th>Invoice</th><th>Customer</th><th>Method</th><th>Reference</th><th>Amount</th></tr></thead><tbody>
      {rows.map(p=><tr key={p.id}><td>{fd(p.date)}</td><td>#{p.number}</td><td>{p.customer||'—'}</td><td>{p.method}</td><td>{p.reference||'—'}</td><td>{money(p.amount)}</td></tr>)}
    </tbody></table>{!rows.length&&<div className="empty">No payments received in this period.</div>}</section>;
}

class ErrorBoundary extends React.Component{
  constructor(p){super(p);this.state={err:null}}
  static getDerivedStateFromError(err){return{err}}
  componentDidCatch(err,info){try{api.log&&api.log(`render error: ${(err&&err.stack)||err}\n${(info&&info.componentStack)||''}`)}catch{}}
  render(){if(!this.state.err)return this.props.children;
    return <div style={{padding:30,font:'15px Segoe UI,Arial,sans-serif',color:'#111'}}><h2>Something went wrong on this screen</h2><p>Your data is safe. The details were saved to the log (Help › Export diagnostics).</p><pre style={{whiteSpace:'pre-wrap',background:'#f1f4f6',padding:12,borderRadius:8,maxHeight:260,overflow:'auto'}}>{String((this.state.err&&(this.state.err.stack||this.state.err))||'').slice(0,1800)}</pre><button onClick={()=>this.setState({err:null})}>Try again</button> <button onClick={()=>window.location.reload()}>Reload</button></div>}
}
window.addEventListener('error',e=>{try{api.log&&api.log(`window error: ${e.message} (${e.filename}:${e.lineno})`)}catch{}});
window.addEventListener('unhandledrejection',e=>{try{api.log&&api.log(`unhandled rejection: ${(e.reason&&e.reason.stack)||e.reason}`)}catch{}});
createRoot(document.getElementById('root')).render(<ErrorBoundary><App/></ErrorBoundary>);
