# Share image

`og-image.html` is the source for `src/Pay.Web/wwwroot/img/og-image.png`, the 1200x630 image that `_Layout.cshtml`
names in `og:image` for every page. Edit the HTML, then render it with headless Chrome from the repository root:

```bash
"/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --hide-scrollbars \
  --window-size=1200,630 --screenshot="$PWD/src/Pay.Web/wwwroot/img/og-image.png" \
  "file:///$PWD/tools/og-image/og-image.html"
```

Check that the result is exactly 1200x630 and keep it under about 300 KB.
