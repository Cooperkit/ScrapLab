'use strict';
(function(){
  const bridge=window.chrome&&window.chrome.webview;
  const status=()=>document.getElementById('rendererState');
  function message(type,payload){
    if(!bridge)return false;
    try{bridge.postMessage(JSON.stringify({type:type,payload:payload||null}));return true}catch(error){console.warn('[ScrapLab Map] Host message failed.',error);return false}
  }
  window.ScrapLabMapHost={
    embedded:!!bridge,
    ready(payload){message('ready',payload)},
    error(error){message('error',{message:error&&error.message?error.message:String(error)})},
    openTool(tool,payload){return message('openTool',{...payload,tool})},
    closeMap(){if(!message('closeMap'))showSession('Return to the ScrapLab app to use World Lab. You can leave this browser tab open.')},
    cancelScan(){return message('cancelScan')},
    beginWindowDrag(){return message('windowDrag')},
    minimizeWindow(){return message('windowMinimize')},
    toggleMaximizeWindow(){return message('windowToggleMaximize')},
    installMapLink(){return message('mapLinkInstall')},
    openBrowser(){
      if(!bridge){showSession();return}
      if(status())status().textContent='OPENING BROWSER';
      message('openBrowser');
    }
  };
  const dialog=document.getElementById('browserSession'),link=document.getElementById('browserSessionUrl'),note=document.getElementById('browserSessionMessage');
  function showSession(text=''){
    link.value=location.href.split('#')[0];note.textContent=text;
    if(!dialog.open)dialog.showModal();
  }
  document.getElementById('closeBrowserSession')?.addEventListener('click',()=>dialog.close());
  document.getElementById('launchBrowser')?.addEventListener('click',()=>{window.ScrapLabMapHost.openBrowser();note.textContent='Keep this desktop map window open while using the browser.'});
  document.getElementById('copyBrowserLink')?.addEventListener('click',async()=>{
    try{await navigator.clipboard.writeText(link.value);note.textContent='Local map link copied.'}
    catch{link.focus();link.select();note.textContent='Press Ctrl+C to copy the selected local link.'}
  });
  if(!bridge){document.getElementById('openBrowser').textContent='MAP SESSION';document.getElementById('launchBrowser').hidden=true;document.getElementById('cancelScan').textContent='STOP WAITING'}
  else document.getElementById('cancelScan').title='Cancel the shared scan for this map and all its browser tabs';
  document.documentElement.classList.toggle('scraplab-embedded',!!bridge);
  const grip=document.getElementById('desktopWindowGrip'),minimize=document.getElementById('desktopWindowMinimize'),maximize=document.getElementById('desktopWindowMaximize'),close=document.getElementById('desktopWindowClose');
  if(grip){grip.addEventListener('mousedown',event=>{if(event.button===0&&!event.target.closest('button'))window.ScrapLabMapHost.beginWindowDrag()});grip.addEventListener('dblclick',event=>{if(event.button===0&&!event.target.closest('button'))window.ScrapLabMapHost.toggleMaximizeWindow()})}
  if(minimize)minimize.addEventListener('click',()=>window.ScrapLabMapHost.minimizeWindow());
  if(maximize)maximize.addEventListener('click',()=>window.ScrapLabMapHost.toggleMaximizeWindow());
  if(close)close.addEventListener('click',()=>window.ScrapLabMapHost.closeMap());
  if(bridge)bridge.addEventListener('message',event=>{
    let detail=event.data;
    if(typeof detail==='string'){try{detail=JSON.parse(detail)}catch{return}}
    const type=detail&&((detail.type)||(detail.Type)),payload=detail&&((detail.payload)||(detail.Payload));
    if(type==='windowState'&&maximize){const maximized=!!(payload&&((payload.maximized)||(payload.Maximized)));maximize.classList.toggle('maximized',maximized);maximize.title=maximized?'Restore':'Maximize';maximize.setAttribute('aria-label',maximize.title)}
    window.dispatchEvent(new CustomEvent('scraplab-host-message',{detail}));
  });
  document.getElementById('openBrowser').addEventListener('click',()=>showSession());
})();
