# 莓鈴桌面寵物 🍓

莓鈴是個戴草莓貝雷帽的小姑娘。她平常會輕輕搖晃、眨眼，點她一下就會踮起腳揮手，手邊冒出小愛心。

**[下載 Windows 桌面寵物](https://github.com/sion-rgb/meilin-desktop-pet/releases/latest/download/Meilin-Desktop-Pet.exe)**　·　[下載透明動畫 GIF](https://github.com/sion-rgb/meilin-desktop-pet/releases/latest/download/Meilin.gif)

![莓鈴眨眼、揮手和打瞌睡的循環動畫](https://github.com/sion-rgb/meilin-desktop-pet/releases/download/v1.0.0/Meilin.gif)

## 怎樣陪莓鈴玩

在 Windows 10 或 11 雙擊 `Meilin-Desktop-Pet.exe`，莓鈴就會到游標所在螢幕的右下角打招呼。動畫已經包進執行檔，可以離線使用。

| 操作 | 莓鈴的反應 |
| --- | --- |
| 點一下莓鈴 | 眨一隻眼，跳起來揮手 |
| 按住莓鈴拖動 | 跟你移到桌面上的新位置 |
| 右鍵選「小睡一下」 | 閉眼打瞌睡，再點一下就會醒來 |
| 右鍵選「寵物大小」 | 可選小巧、標準、放大 |
| 右鍵選「保持置頂」 | 切換是否顯示在其他視窗上方 |
| 雙擊通知區的莓鈴圖示 | 回到游標所在螢幕的右下角 |
| 右鍵選「離開」 | 關閉桌面寵物 |

## 從原始碼建置

在裝有 .NET Framework 4.x 的 Windows 電腦上，於儲存庫根目錄執行以下指令。

```powershell
.\build.ps1
```

成品會出現在 `dist/Meilin-Desktop-Pet.exe`。建置會直接使用 `assets/` 裡的三段透明 GIF 和圖示。

## 動畫製作

角色姿勢由內建圖像生成工具繪製。[完整美術提示詞](art/prompt.txt) 和 [四格透明原畫](art/pose-sheet.png) 均隨原始碼提供。

`tools/bake_pet.py` 會將姿勢轉成 GIF。待機共 52 格，揮手 33 格，小睡 46 格。要重新輸出動畫與圖示，可在裝有 Python、Pillow、NumPy 和 OpenCV 的環境執行 `python tools/bake_pet.py`。三段動畫與圖示會輸出至 `assets/`，合併預覽會寫入 `dist/Meilin.gif`。
