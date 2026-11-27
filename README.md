# 莓鈴桌面寵物 🍓

莓鈴是個戴草莓貝雷帽的小姑娘。她會說日語、眨眼、揮手、害羞、跳舞和散步，還會對你的觸碰和拖動作出反應。

**[itch.io 免費下載](https://sion-rgb.itch.io/meilin-desktop-pet)**　·　[GitHub 下載 Windows 版](https://github.com/sion-rgb/meilin-desktop-pet/releases/latest/download/Meilin-Desktop-Pet.exe)　·　[下載透明動畫 GIF](https://github.com/sion-rgb/meilin-desktop-pet/releases/latest/download/Meilin.gif)

![莓鈴揮手、害羞、跳舞和散步的循環動畫](https://github.com/sion-rgb/meilin-desktop-pet/releases/download/v1.1.0/Meilin.gif)

## 怎樣陪莓鈴玩

在 Windows 10 或 11 雙擊 `Meilin-Desktop-Pet.exe`，莓鈴就會到游標所在螢幕的右下角打招呼。動畫、語音和音效已經包進執行檔，可以離線使用。

若舊版莓鈴正在執行，開啟新版時會自動切換到新版。

| 操作 | 莓鈴的反應 |
| --- | --- |
| 點一下莓鈴的身體 | 眨一隻眼，跳起來揮手、用日語打招呼 |
| 點一下莓鈴的頭 | 害羞地捧起臉、冒出愛心和說話 |
| 雙擊莓鈴 | 開心跳舞並說話 |
| 按住莓鈴拖動 | 露出驚訝的表情，放下後會開心起來 |
| 稍等一會 | 莓鈴會自己散步、跳舞，偶爾用日語說說心情 |
| 右鍵選「小睡一下」 | 說晚安後閉眼打瞌睡，再點一下就會醒來 |
| 右鍵選「自由活動」 | 開啟或關閉自動動作 |
| 右鍵選「聲音設定」 | 分別開關語音、音效和自動說話，亦可調整音量 |
| 右鍵選「摸摸頭」、「跳跳舞」或「散散步」 | 隨時邀請莓鈴做指定的動作 |
| 右鍵選「寵物大小」 | 可選小巧、標準、放大 |
| 右鍵選「保持置頂」 | 切換是否顯示在其他視窗上方 |
| 雙擊通知區的莓鈴圖示 | 回到游標所在螢幕的右下角 |
| 右鍵選「離開」 | 關閉桌面寵物 |

莓鈴會從內建的 25 句日語台詞中，按互動和閒置情況選擇說話內容。語音設定會在下次開啟時保留。

## 從原始碼建置

在裝有 .NET Framework 4.x 的 Windows 電腦上，於儲存庫根目錄執行以下指令。

```powershell
.\build.ps1
```

成品會出現在 `dist/Meilin-Desktop-Pet.exe`。建置會直接使用 `assets/` 裡的透明 GIF 和圖示。

## 動畫製作

角色姿勢由內建圖像生成工具繪製。[原始美術提示詞](art/prompt.txt)、[新增動作提示詞](art/extra-prompt.txt) 和透明原畫均隨原始碼提供。

`tools/bake_pet.py` 會將姿勢轉成 GIF。要重新輸出動畫與圖示，可在裝有 Python、Pillow、NumPy 和 OpenCV 的環境執行 `python tools/bake_pet.py`。七段動畫與圖示會輸出至 `assets/`，合併預覽會寫入 `dist/Meilin.gif`。

## 語音與音效

日語台詞使用 [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M) 的 `jf_alpha` 音色離線製作。模型頁列出訓練素材的來源與署名，包括 [Koniwa](https://github.com/koniwa/koniwa) 和 [SIWIS](https://datashare.ed.ac.uk/handle/10283/2353)。音效由 `tools/make_audio.py` 合成，完整日語台詞載於 `art/voice-lines.json`。

重新產生語音需要 Python 3.12、`kokoro-onnx`、`misaki-fork[ja]`、`unidic-lite` 和 Kokoro v1.0 模型檔案。建議在獨立環境執行，並用 `python tools/make_audio.py --model-dir <模型資料夾>` 指定模型路徑。

模型資料夾需要 [Kokoro v1.0 ONNX 和 voices 檔](https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0)，以及模型的 [config.json](https://huggingface.co/hexgrad/Kokoro-82M/blob/main/config.json)。若獨立環境中安裝的 `unidic` 沒有字典，可在該環境移除 `unidic`，讓 `fugashi` 使用已安裝的 `unidic-lite`。
