# 🎯 Focus Craft — diqqatni jamlashga yordam beruvchi o'yin (Unity 6, ochiq kod)

**Focus Craft** — ish va o'qishga diqqatni jamlashni o'yinga aylantiradigan Unity 6 loyihasi. Siz haqiqatan ishlaysiz (Pomodoro taymer), buning uchun tanga va XP olasiz, o'z xonangizni qurasiz, tanaffusda esa **Break Run** degan cheksiz yugurish o'yinini o'ynaysiz.

Loyiha **ochiq kodli va bepul**. Unity'da birinchi shaxs xona, qurish rejimi (build mode), saqlash tizimi, mini-o'yin va hammasini kod orqali yig'ish qanday qilinadi — shularni o'rganish uchun yaxshi misol.

> English summary is at the bottom.

---

## ✨ Nimalar bor

- **Pomodoro taymer** (5 / 15 / 25 / 50 daqiqa) — haqiqiy soat bo'yicha ishlaydi; har fokus daqiqasi uchun tanga va XP
- **Vazifalar ro'yxati** — mukofot faqat haqiqatan fokus qilingan vazifa uchun (`5 + 0.3 × daqiqa` tanga)
- **Xonani qurish (Build Mode):** o'lcham, deraza/eshik, pol va devor materiallari, ranglar, 30+ mebel, tayyor uslublar
- **Hayotiy harakatlar:** chiroqni yoqish/o'chirish, karavotda uxlash; yorug'lik haqiqiy kun vaqtiga qarab o'zgaradi
- **Kunlik maqsadlar va streak** — har kuni fokus qilsangiz mukofot 50% gacha oshadi
- **Desk Mode** — fokus paytida o'yin ekran burchagidagi kichik oynaga aylanadi
- **Algebra doskasi** — chiziqli, kvadrat tenglamalar va 2×2 sistemalarni qadam-baqadam yechish
- **Break Run** — 3 yo'lakli runner: Focus Gate (to'g'ri javobli yo'lakdan o'tish), Focus Time (sekinlashuv), Focus Shield
- **F12** — xona suratini olish

## 🚀 Ishga tushirish

1. [Unity Hub](https://unity.com/download) orqali **Unity 6000.6.2f1** o'rnating.
2. Klon qiling va Unity Hub'da **Add project from disk** bilan oching:
   ```bash
   git clone https://github.com/aliiy-dev/focus-craft.git
   ```
3. `Assets/Scenes/MainScene.unity` ni ochib ▶ **Play** bosing. (Break Run — `BreakRun.unity`.)

Qo'shimcha pullik paket kerak emas.

## 🎮 Asosiy boshqaruv

| Tugma | Vazifa |
| --- | --- |
| W A S D + sichqoncha | Xonada yurish va qarash |
| E yoki LMB | Ishlatish (stol, chiroq, karavot, eshik) |
| B | Qurish rejimi (ichida E — burish) |
| T | Vazifalar paneli |
| F12 | Xona surati |
| Break Run: A / D, W / Space, S, F | Yo'lak, sakrash, umbaloq, Focus Time |

## 📁 Kod tuzilishi

| Papka | Nima bor |
| --- | --- |
| `Assets/Scripts/Core/` | Saqlash, XP/daraja, Pomodoro taymer, kunlik vazifalar, yutuqlar, algebra masalalari |
| `Assets/Scripts/Room/` | Xona geometriyasi, mebel katalogi, tayyor uslublar, interaktiv narsalar |
| `Assets/Scripts/Gameplay/` | Break Run runner o'yini va to'siqlar |
| `Assets/Scripts/UI/` | Interfeys, Desk Mode, algebra doskasi |
| `Assets/Scripts/Build/` | Xonani qurish rejimi (Build Mode) |
| `Installer/` | Windows o'rnatuvchi (Inno Setup) skripti |

## 📜 Litsenziya

- **Kod** — [MIT](LICENSE).
- **Teksturalar** — Poly Haven, CC0 (`Assets/ThirdParty/PolyHaven/LICENSE.txt`).
- **External Dependency Manager** — Apache 2.0 (Google). **LevelPlay** reklama SDK Unity Package Manager orqali yuklanadi.

## 🤝 Hissa qo'shish

Issue va Pull Request'lar ochiq. Foydali bo'lsa ⭐ bosing.

---

## English

**Focus Craft** is an open-source Unity 6000.6.2f1 game that rewards real focus time: a real-clock Pomodoro timer earns coins and XP, you design your own first-person room (build mode, 30+ furniture items, materials, presets), keep daily streaks, solve algebra on a whiteboard, and play **Break Run**, a 3-lane endless runner with "focus gates". Open `Assets/Scenes/MainScene.unity` and press Play. Code under [MIT](LICENSE); textures from Poly Haven (CC0).
