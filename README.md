# Multi-Enceintes

Faire sortir le son d'un PC Windows sur **plusieurs enceintes à la fois** (Bluetooth et filaires), comme un petit home cinéma, avec les enceintes qu'on a déjà.

## Ce que fait le logiciel

- **Un seul bouton** : reconnecte les enceintes Bluetooth, redirige le son du PC, synchronise, puis diffuse.
- **Plan de la chambre** : on glisse chaque enceinte à sa place pour répartir la gauche, la droite et l'arrière.
- **Synchronisation automatique** : le micro du PC mesure le décalage entre les enceintes pour supprimer l'écho.
- **Réglages par enceinte** : volume, basses, aigus, décalage, mode stéréo.
- **Ambiances** : Normal, Cinéma, Musique.

## Ce qu'il faut

- Windows 10 ou 11, 64 bits.
- Une sortie audio virtuelle : **Steam Streaming Speakers** (installée avec Steam) ou **VB-CABLE**.
- Des enceintes déjà appairées (Bluetooth) ou branchées.
- Un micro, pour la synchronisation automatique.

## Construire et lancer

Aucun outil à installer : le compilateur C# fourni avec Windows suffit. Dans PowerShell, depuis le dossier du projet :

```powershell
powershell -ExecutionPolicy Bypass -File .\construire.ps1
```

Puis ouvrir `Multi-Enceintes.exe`, allumer les enceintes et appuyer sur le bouton central (ou la barre d'espace).

## À savoir

- Le Bluetooth ajoute du retard : pour la musique ce n'est pas gênant, mais on peut voir un décalage avec l'image dans les jeux et les vidéos.
- Essayé avec deux enceintes Bluetooth. Avec davantage, des coupures sont possibles, car le PC n'a qu'une puce Bluetooth.
- L'effet arrière est simulé à partir du son stéréo, ce n'est pas un vrai 5.1.
- Pendant la synchronisation, le son du micro reste en mémoire : rien n'est enregistré sur le disque ni envoyé.
- En cliquant sur **Arrêter** ou en fermant la fenêtre, le logiciel remet la sortie son habituelle.

## Organisation du code

| Fichier | Rôle |
|---|---|
| `src/Audio.cs` | Capture, diffusion, synchronisation, reconnexion Bluetooth |
| `src/Controles.cs` | Éléments graphiques |
| `src/Fenetre.cs` | Fenêtre principale et réglages enregistrés |
| `construire.ps1` | Fabrique le `.exe` |
| `icone.ps1` | Dessine l'icône |
| `test-enceintes.ps1` | Premier essai en ligne de commande |
