                                                                                                                                   
window.VexPaletteRulesData = {
  "ruleVersion": 7,
  "source": "CodeWF.Avalonia 12.2.0.1",
  "derivation": {
    "light": {
      "muted": "ink@64%",
      "disabledText": "ink@40%",
      "disabledBg": "ink@6%",
      "accentInk": "mix(ink->accent,40%)",
      "fieldBorder": "mix(paper->ink,55%)",
      "border": "ink@12%",
      "controlBorder": "ink@20%",
      "hover": "ink@5%",
      "raised": "ink@4%",
      "selected": "accent@12%",
      "accentSoft": "accent@10%",
      "selection": "accent@24%",
      "statusSoft": "status@12%",
      "scrim": "black@40%",
      "primaryHover": "mix(accent->paper,8%)",
      "primaryPressed": "mix(accent->ink,10%)",
      "gradientEnd": "mix(accent->white,25%)"
    },
    "dark": {
      "muted": "ink@64%",
      "disabledText": "ink@40%",
      "disabledBg": "ink@6%",
      "accentInk": "mix(ink->accent,40%)",
      "fieldBorder": "mix(paper->ink,55%)",
      "border": "ink@16%",
      "controlBorder": "ink@26%",
      "hover": "ink@7%",
      "raised": "ink@6%",
      "selected": "accent@18%",
      "accentSoft": "accent@16%",
      "selection": "accent@30%",
      "statusSoft": "status@18%",
      "scrim": "black@60%",
      "primaryHover": "mix(accent->white,8%)",
      "primaryPressed": "mix(accent->black,12%)",
      "gradientEnd": "mix(accent->paper,20%)"
    }
  },
  "statusDefaults": {
    "light": {
      "danger": "#DC2626",
      "success": "#15803D",
      "warning": "#B45309",
      "info": "#4338CA"
    },
    "dark": {
      "danger": "#F87171",
      "success": "#4ADE80",
      "warning": "#FBBF24",
      "info": "#A5B4FC"
    }
  },
  "density": {
    "compact": {
      "fontSize": [
        11,
        12,
        14,
        17,
        22
      ],
      "controlHeight": [
        24,
        28,
        34
      ],
      "padding": [
        4,
        8,
        12
      ],
      "gap": [
        4,
        8,
        12
      ],
      "cornerRadius": [
        4,
        6,
        8
      ],
      "listRowHeight": 26,
      "iconSize": 14
    },
    "normal": {
      "fontSize": [
        12,
        14,
        16,
        20,
        26
      ],
      "controlHeight": [
        28,
        32,
        38
      ],
      "padding": [
        6,
        10,
        14
      ],
      "gap": [
        6,
        10,
        16
      ],
      "cornerRadius": [
        6,
        8,
        10
      ],
      "listRowHeight": 30,
      "iconSize": 16
    },
    "relaxed": {
      "fontSize": [
        12,
        15,
        17,
        21,
        28
      ],
      "controlHeight": [
        32,
        36,
        44
      ],
      "padding": [
        8,
        12,
        18
      ],
      "gap": [
        8,
        12,
        20
      ],
      "cornerRadius": [
        8,
        10,
        12
      ],
      "listRowHeight": 36,
      "iconSize": 18
    }
  },
  "markdownSizeTiers": {
    "compact": 13,
    "normal": 15,
    "relaxed": 17
  },
  "componentOverrides": {
    "CodeWFLogDesktopNotificationMutedForeground": "notificationMuted",
    "PgSelectedText": "StudioOnPrimary"
  },
  "derivedComponentKeys": {
    "notificationMuted": "ink@85%"
  },
  "markdownNeutralLadder": {
    "light": {
      "text": "#30343B",
      "muted": "#606770",
      "border": "#DDE1E5",
      "codeBg": "#F6F7F8",
      "tintPaper": "#FFFFFF"
    },
    "dark": {
      "text": "#E4E5E7",
      "muted": "#AFB4BB",
      "border": "#484C53",
      "codeBg": "#292B2F",
      "tintPaper": "#202124"
    }
  },
  "default": "teal",
  "palettes": {
    "graphite": {
      "label": "石墨",
      "en": "Graphite",
      "note": "无彩色 · 明度对比",
      "recommended": true,
      "light": {
        "paper": "#FFFFFF",
        "surface": "#F4F4F5",
        "ink": "#18181B",
        "accent": "#3F3F46"
      },
      "dark": {
        "paper": "#101012",
        "surface": "#1C1C1F",
        "ink": "#F4F4F5",
        "accent": "#D4D4D8"
      }
    },
    "indigo": {
      "label": "靛蓝",
      "en": "Indigo",
      "note": "经典蓝 · 日常默认",
      "recommended": true,
      "light": {
        "paper": "#FDFDFE",
        "surface": "#F2F2F5",
        "ink": "#1B1D2E",
        "accent": "#4338CA"
      },
      "dark": {
        "paper": "#12131F",
        "surface": "#1B1C24",
        "ink": "#E6E7F2",
        "accent": "#A5B4FC"
      }
    },
    "teal": {
      "label": "鼠尾草",
      "en": "Sage",
      "note": "暖白鼠尾草 · 温润写作",
      "recommended": true,
      "light": {
        "paper": "#F5F5F1",
        "surface": "#F1F4EF",
        "ink": "#303B35",
        "accent": "#6F8F7D"
      },
      "dark": {
        "paper": "#1A1F1D",
        "surface": "#1E2422",
        "ink": "#D4DDD7",
        "accent": "#A2BEAD"
      }
    },
    "pine": {
      "label": "松绿",
      "en": "Pine",
      "note": "松绿 · 沉稳专注",
      "recommended": true,
      "light": {
        "paper": "#FBFDF9",
        "surface": "#F0F6EF",
        "ink": "#16241A",
        "accent": "#166534"
      },
      "dark": {
        "paper": "#0F1511",
        "surface": "#17211B",
        "ink": "#E2EFE6",
        "accent": "#86EFAC"
      }
    },
    "sky": {
      "label": "天青",
      "en": "Sky",
      "note": "天青 · 清朗开阔",
      "recommended": false,
      "light": {
        "paper": "#FBFDFF",
        "surface": "#EDF4FA",
        "ink": "#0F2233",
        "accent": "#0369A1"
      },
      "dark": {
        "paper": "#0D1420",
        "surface": "#16202E",
        "ink": "#DDEBF7",
        "accent": "#7DD3FC"
      }
    },
    "amber": {
      "label": "琥珀",
      "en": "Amber",
      "note": "暖金 · 长时阅读",
      "recommended": false,
      "light": {
        "paper": "#FEFDF9",
        "surface": "#F8F3E8",
        "ink": "#241E10",
        "accent": "#B45309"
      },
      "dark": {
        "paper": "#171310",
        "surface": "#221C15",
        "ink": "#F3EDDF",
        "accent": "#FCD34D"
      }
    },
    "crimson": {
      "label": "绯红",
      "en": "Crimson",
      "note": "绯红 · 鲜明活力",
      "recommended": false,
      "light": {
        "paper": "#FEFCFC",
        "surface": "#F6F1F0",
        "ink": "#2A1517",
        "accent": "#BE123C"
      },
      "dark": {
        "paper": "#170F11",
        "surface": "#211A1C",
        "ink": "#F6E7E9",
        "accent": "#FDA4AF"
      }
    },
    "violet": {
      "label": "紫晶",
      "en": "Violet",
      "note": "紫晶 · 创意整理",
      "recommended": false,
      "light": {
        "paper": "#FDFCFE",
        "surface": "#F3F1F5",
        "ink": "#1F1729",
        "accent": "#6D28D9"
      },
      "dark": {
        "paper": "#131019",
        "surface": "#1C1A24",
        "ink": "#ECE7F5",
        "accent": "#C4B5FD"
      }
    },
    "terracotta": {
      "label": "陶土",
      "en": "Terracotta",
      "note": "暖陶 · 灵感手记",
      "recommended": false,
      "light": {
        "paper": "#FEFCFA",
        "surface": "#F8F0E9",
        "ink": "#2B1E14",
        "accent": "#C2410C"
      },
      "dark": {
        "paper": "#171210",
        "surface": "#231A15",
        "ink": "#F4EAE2",
        "accent": "#FDBA74"
      }
    }
  }
};
