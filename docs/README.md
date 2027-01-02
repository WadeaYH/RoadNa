# RoadNa JO documents

| File | What it is | How to open it |
|---|---|---|
| [RoadNa-documentation.pdf](RoadNa-documentation.pdf) | The project documentation | Click it: GitHub shows it in the browser |
| [RoadNa-documentation.docx](RoadNa-documentation.docx) | The same document for Word | Download it to change it |
| [RoadNa-presentation.html](RoadNa-presentation.html) | The animated presentation | Open it here, press **Download raw file**, then double-click the download |
| [RoadNa-video.mp4](RoadNa-video.mp4) | One report in 36 seconds, without sound | Click it, or press **Download raw file** and double-click the download |

In the presentation, the arrow keys move and **B** jumps to the business model. **T** switches between light, dark and glass, **F** is full screen, **N** shows the notes and **R** replays a slide. It works offline. If the video cannot play, each slide shows its last picture.

The pictures show sample data.

## Change them

**The documentation:** change the Word file. Then click the contents page, press **F9**, and save it as a PDF with the same name.

**The presentation:** change `source/presentation.html`, then run this from the `RoadNa` folder (needs Python):

```powershell
python docs\source\build.py
```

`source/report.py` is the script that first made the Word file. The animated pictures of the main README are in [readme](readme/).
