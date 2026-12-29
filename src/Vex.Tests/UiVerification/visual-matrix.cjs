const fs = require('node:fs')
const path = require('node:path')
const {spawn} = require('node:child_process')
const root = path.resolve(__dirname, '../../..')
const [directory, phase='all', filter=''] = process.argv.slice(2).filter(arg=>arg!=='--profiles')
if (!directory || !['all','prototype','native','compare','report','list'].includes(phase))
  throw Error('visual-matrix.cjs <directory> [all|prototype|native|compare|report|list] [group]')
const output = path.resolve(directory)
const extra = ['01','03','05','16','31','32','35','37','38','41']
const groups = []
if (process.argv.includes('--profiles')) {
  const palettes = fs.readFileSync(path.join(root,'src/Vex/Styles/palettes.css'),'utf8')
  const keys = new Set(Array.from(palettes.matchAll(/data-palette="([^"]+)"/g),m=>m[1]))
  const typography = JSON.parse(fs.readFileSync(path.join(root,'src/Vex/Styles/typography-themes.json'),'utf8').replace(/^\uFEFF/,''))
  if(!keys.size||!typography.length)throw Error('Empty appearance catalog')
  for(const theme of ['light','dark']){
    const add=(field,value,scenes)=>groups.push({key:[theme,field,value].join('-'),width:1440,height:900,scale:1,theme,scenes,[field]:value})
    for(const key of keys)add('palette',key,['01','07'])
    for(const item of typography)add('typography',item.key,['01','03'])
    for(const language of ['zh-Hant','en-US','ja-JP'])add('language',language,['01','08','35'])
  }
} else for (const [width,height] of [[1440,900],[1180,760],[960,600],[800,540]])
  for (const theme of ['light','dark'])
    for (const scale of width === 1440 ? [1,1.25,1.5,2] : [1,1.5])
      groups.push({key:[theme,width+'x'+height,scale*100].join('-'),width,height,scale,theme,scenes:width === 1440 ? [] : extra})
if (filter && !groups.some(g=>g.key.includes(filter))) throw Error('Unknown group')
const selected=groups.filter(g=>g.key.includes(filter))
const env = {...process.env,NODE_PATH:[path.join(root,'design/tests/node_modules'),process.env.NODE_PATH].filter(Boolean).join(path.delimiter),VEX_PREVIEW_PORT:process.env.VEX_PREVIEW_PORT || '4387',VEX_PARITY_PLATFORM:process.env.VEX_PARITY_PLATFORM || 'windows'}
env.VEX_PREVIEW_URL = 'http://127.0.0.1:'+env.VEX_PREVIEW_PORT+'/design/'
const run = (file,args,options) => new Promise((resolve,reject)=>{
  const p = spawn(file,args,{cwd:root,env:options,stdio:'inherit'})
  p.once('error',reject)
  p.once('exit',code=>code===0 ? resolve() : reject(Error(file+' exit '+code)))
})
async function main(){
  if (phase==='list') return console.log(selected,selected.reduce((n,g)=>n+(g.scenes.length||41),0))
  fs.mkdirSync(output,{recursive:true})
  const failed=[]
  let server
  try {
    if (phase==='prototype'||phase==='all'){
      server=spawn(process.execPath,['design/scripts/preview.cjs'],{env,cwd:root,stdio:['ignore','pipe','inherit']})
      await new Promise((resolve,reject)=>{
        server.once('error',reject)
        server.once('exit',()=>reject(Error('preview failed')))
        server.stdout.once('data',resolve)
      })
    }
    for(const group of phase==='report' ? [] : selected){
      const dir=path.join(output,group.key)
      const proto=path.join(dir,'prototype'),native=path.join(dir,'native')
      const invalid=path.join(dir,'incomplete')
      fs.mkdirSync(dir,{recursive:true})
      fs.writeFileSync(invalid,phase)
      const options={...env,VEX_PARITY_OUTPUT:native,VEX_PARITY_SCENES:group.scenes.join(','),
        VEX_PARITY_LANGUAGE:group.language||'zh-CN', VEX_PARITY_PALETTE:group.palette||'indigo',
        VEX_PARITY_TYPOGRAPHY:group.typography||'Simple',
        VEX_PARITY_WIDTH:String(group.width),VEX_PARITY_HEIGHT:String(group.height),
        VEX_PARITY_THEME:group.theme,VEX_PARITY_SCALE:String(group.scale)}
      console.log('GROUP',group.key)
      for(const step of phase==='all'?['prototype','native','compare']:[phase]){
        try {
          const pending=part=>path.join(dir,part+'.pending')
          if(step==='compare' && ['prototype','native'].some(part=>fs.existsSync(pending(part))))throw Error('Recapture incomplete inputs first')
          if(step!=='compare')fs.writeFileSync(pending(step),group.key)
          if(step==='prototype')await run(process.execPath,['design/tests/capture-parity.cjs',proto,...group.scenes],options)
          if(step==='native')await run('dotnet',['run','--project','tests/Vex.Tests','-c','Debug','--no-build','--','-method','Vex.Tests.UiVerification.WorkbenchParityTests.CaptureIsolatedScene'],options)
          if(step!=='compare')fs.unlinkSync(pending(step))
          if(step==='compare')await run(process.execPath,[path.join(__dirname,'compare-workbench.cjs'),proto,native,path.join(dir,'comparison')],options)
          if(step==='compare')fs.unlinkSync(invalid)
        }catch(e){failed.push([group.key,step,e.message]);console.error('FAILED',failed.at(-1));break}
      }
    }
  }finally{if(server)server.kill()}
  if(['all','compare','report'].includes(phase))require('./visual-report.cjs')(selected,output)
  if(failed.length)throw Error(JSON.stringify(failed))
}
main().catch(e=>{console.error(e);process.exitCode=1})
