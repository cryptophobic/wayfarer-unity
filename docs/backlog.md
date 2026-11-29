# Отложено на потом

- **Большая карта (WorldBig, 360×264): производительность.** В редакторе предупреждение
  `Ran out of Graphics Ring Buffer space` (много геометрии сразу). Решать, когда начнётся
  геймплей исследования мира: грузить ближние биомы/регионы, выгружать дальние (стриминг
  по регионам), упрощать дальние модели (LOD), объединять меши.
- **Стойка зверей и людей на крутых склонах** (см. `docs/characters-plan.md`).
- **Препятствия на проходах** — красные кубы-заглушки (`WorldView.BuildMarkers`): нужны
  модели по видам из генератора (`worldgen/rules.py`: fallen tree, bramble thicket, giant
  cobweb, dark tunnel, roaring bonfire, hungry troll, rockfall, sheer cliff, sleeping giant,
  greedy guard, locked gate). Столбики дверей (коричневые/фиолетовые) — тоже заглушки.
