# Improvements archive

Open rows: [IMPROVEMENTS.md](IMPROVEMENTS.md)

## Closed

| Finding | Tool | Change | Outcome |
|---|---|---|---|
| **I0** a background-less panel rendered as a blank white PNG | `screenshot` | the VisualBrush is drawn over the element's descendant bounds with `Stretch=None` instead of an absolute viewbox | fixed before 0.1.0; locked by `Screenshot_OfAPanelWithNoBackground_RendersItsChildren` |
