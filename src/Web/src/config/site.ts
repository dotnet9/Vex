                                        
export const SITE = {
                                             
  url: 'https://vex.codewf.com',
           
  brand: {
    name: '维刻',
    en: 'Vex',
    slogan: '写下想法，看见脉络',
    desc: '本地优先的开源 Markdown 写作空间。',
  },
            
  repo: 'https://github.com/dotnet9/Vex',
  releases: 'https://github.com/dotnet9/Vex/releases',
  releasesLatest: 'https://github.com/dotnet9/Vex/releases/latest',
  issues: 'https://github.com/dotnet9/Vex/issues/new/choose',
              
  home: 'https://codewf.com',
  docsSite: 'https://doc.codewf.com',
  author: '沙漠尽头的狼 / CodeWF',
     
                                                  
                                                                       
                                                
                                                           
                                                           
     
  giscus: {
    enabled: false,
    repo: 'dotnet9/Vex',
    repoId: '',                              
    category: 'General',
    categoryId: '',                                 
    mapping: 'url',
    reactionsEnabled: '1',
  },
                                       
  analytics: {
    provider: '51la',
    key: '',                                     
  },
} as const;

                                                    
export const DOWNLOADS = [
  {
    platform: 'Windows', arch: 'x64',
    file: 'Vex-v{version}-win-x64-setup.exe',
    hint: '安装器或 ZIP 绿色版，无需安装 .NET 运行时。',
    note: '签名与系统兼容性见对应版本说明。', available: true,
  },
  {
    platform: 'macOS', arch: 'Apple Silicon · ARM64',
    file: 'Vex-{version}-osx-arm64.dmg',
    hint: '挂载 DMG 并将 Vex.app 拖到 Applications，也提供 ZIP。',
    note: '签名与公证状态见对应版本说明。', available: true,
  },
  {
    platform: 'macOS', arch: 'Intel · x64',
    file: 'Vex-{version}-osx-x64.dmg',
    hint: '为 Intel 芯片选择 x64 安装包。',
    note: '签名与公证状态见对应版本说明。', available: true,
  },
  {
    platform: 'Linux', arch: 'x64 · amd64',
    file: 'Vex-v{version}-linux-x64.deb',
    hint: 'Debian/Ubuntu 使用 DEB，其他环境可选择 tar.gz 绿色版。',
    note: '', available: true,
  },
  {
    platform: 'Linux', arch: 'ARM64 · aarch64',
    file: 'Vex-v{version}-linux-arm64.deb',
    hint: '按系统架构选择 ARM64 DEB 或 tar.gz。',
    note: '', available: true,
  },
] as const;
