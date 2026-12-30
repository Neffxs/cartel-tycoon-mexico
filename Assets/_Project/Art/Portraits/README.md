# Potret Karakter Capo & Letnan (.png Sprite 2D and UI)

9 potret asli terpasang (512x640, aspek 4:5), dimuat
`CharacterPortraitDatabase` ke kartu suksesi Capo, modal
Letnan, dan dialog cerita. Salinan runtime untuk build
Android ada di `Assets/Resources/Portraits/` (nama sama);
sinkronkan bila file di folder ini diganti.

## Pemetaan file -> karakter (archetype)

- capo.png — Don Alejandro "El Patron" Ruiz, Capo utama
  (pria kumis, kalung emas; crop dari screenshot Gemini)
- marco.png — Marco "El Martillo" Vega (Sicario/Enforcer,
  jaket kulit + kacamata hitam)
- lucia.png — Dr. Lucia Ferrer (Chemistry, jas lab)
- ernesto.png — Ernesto Salas (Finance/Accountant, jas +
  dasi merah)
- rosa.png — Rosa Delgado (Cultivation/Agronomist, topi
  jerami)
- diego.png — Diego Fuentes (Logistician, pemuda topi
  terbalik)
- carmen.png — Carmen Ortiz (Smuggling/pilot, goggles)
- javier.png — Javier "El Abogado" Luna (Consigliere,
  rompi + kacamata bulat)
- valeria.png — Valeria Rios (Engineer, helm proyek)

ID cerita `alejandro` otomatis memakai capo.png. Archetype
(cultivation/chemistry/smuggling/finance/sicario/
consigliere/engineer/logistician) memakai potret perwakilan
di atas. Bila .png hilang, dipakai siluet poster gelap
prosedural. Karakter cerita lain (cardenas/salazar/cuervo)
tetap potret prosedural, tidak meminjam wajah letnan.
