   
                                                
                                              
                                          
  
                               
                                                                                    
                                      
                                             
                                             
                                       
                                   
                                    
   
import fs from 'node:fs';
import path from 'node:path';

const fromRoot = (...segs: string[]) => path.resolve(process.cwd(), ...segs);

export const exists = (rel: string) => {
  try {
    return fs.existsSync(fromRoot('public', 'assets', 'vex', rel));
  } catch {
    return false;
  }
};

export const assetUrl = (rel: string) => `/assets/vex/${rel.split('/').map(encodeURIComponent).join('/')}`;

                                          
export function pickMedia(candidates: string[]): { src: string; animated: boolean } | null {
  for (const rel of candidates) {
    const full = rel.startsWith('media/') ? rel : `media/${rel}`;
    if (exists(full)) return { src: assetUrl(full), animated: /\.gif$/i.test(full) };
  }
  return null;
}

                                        
const currentShots: Record<string, string> = {
  'views-instant': '主界面',
  'workspace': '工作区与大纲',
  'views-source': '源码对照',
  'source-preview': '源码对照',
  'views-read': '阅读视图',
  'views-mindmap': '思维导图',
  'mindmap-structures': '思维导图',
  'mindmap-dark': '思维导图',
  'appearance-themes': '外观与配色',
  'markdown-formulas': '公式与代码',
  'markdown-mermaid': 'Mermaid图表',
  'export-formats': '导出设置',
};

export const media = (base: string) => {
                                           
  const recordings: Record<string, string> = {
    'views-switch': '四视图切换',
    'outline-reading': '大纲导航与阅读跟随',
    'appearance-themes': '外观切换',
  };
  const recording = recordings[base] ? `images/${recordings[base]}.gif` : null;
  if (recording && exists(recording)) return { src: assetUrl(recording), animated: true };
  const current = currentShots[base] ? `images/${currentShots[base]}.png` : null;
  return current && exists(current)
    ? { src: assetUrl(current), animated: false }
    : pickMedia([`${base}.gif`, `${base}.png`]);
};

                                            
export const staticFile = (name: string): { src: string; animated: boolean } => ({
  src: `/${name}`,
  animated: false,
});
