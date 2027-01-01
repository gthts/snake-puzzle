# Snake Puzzle

**A fully vibe coded game for the Tilt Five (tilt5) AR glasses.**

A loop puzzle on your tabletop: a friendly snake hides in the walls of the board, and you find it by tearing all the
other walls out.

[**Download installer**](https://github.com/gthts/snake-puzzle/releases/download/v1.9.2/SnakePuzzle-1.9.2-Setup.exe) ·
[**Download portable version**](https://github.com/gthts/snake-puzzle/releases/download/v1.9.2/SnakePuzzle-1.9.2-portable.zip)

![The snake follows the solved loop](docs/screenshots/snake.png)

## How it plays

- **Find the snake.** It is one closed path along the walls that never crosses or touches itself.
- **Read the numbers.** Each number tells how many walls of its cell belong to the snake.
- **A quiet hint.** If a mistake stays on the board for two minutes, a snake starts to hiss softly every 30 seconds.
- **Tear out the rest.** Point at a wall with the wand, hold the trigger, pull and let go. Changed your mind? Rest on the
  foundation stones, then tap to put it back, or undo as far as you like.
- **Or take on the twins.** On the pentagon, Kagome and kite boards, two snakes that share no wall cross each other. Each cell has two
  numbers, and you push the stick forward to paint runs of walls in the two snake colours.
- **Play together.** A second pair of glasses with its wand can join at any time. Both work on the same board; you see
  the other pointer only faintly.
- **Get help when you want it.** A number turns red when too few walls are left around it, the stick lights up a whole
  run of walls, and X shows the solution.

Seven board types (triangles, squares, pentagons, hexagons, kites, snub squares, and Kagome, a weave of hexagons and triangles where only the
hexagons carry numbers) in four sizes, four themes. Every puzzle is generated on the
spot, has exactly one solution and can be solved without guessing. Languages: English, German.

## Screenshots

| | |
|---|---|
| ![Main menu](docs/screenshots/menu.png) | ![A pentagon board](docs/screenshots/pentagons.png) |
| ![How to play](docs/screenshots/help.png) | ![The twin snakes](docs/screenshots/twins.png) |

## Requirements

- Windows 10 or 11 (64 bit)
- Tilt Five glasses with wand and the Tilt Five driver. Without glasses the game runs in a window with mouse and
  keyboard.

The installer and the program are not code-signed, so Windows SmartScreen may warn you on first start.

## Controls

| Wand | Mouse / keyboard | Action |
|---|---|---|
| Aim, hold trigger, pull, let go | drag with the left button | tear out a wall |
| Rest on foundation stones, then trigger | click | put the wall back |
| Stick while aiming | arrow keys | light up the run of walls |
| Stick forward while aiming (twins) | arrow up | paint the run of walls |
| 1 / 2 (hold to repeat) | 1 / 2 | undo / redo |
| X | X | show or hide the solution |
| T5 or B | Esc | pause |
| Stick and A | arrow keys and Enter | choose in menus |

## About this project

All code, graphics, sounds and texts were made by an AI (Claude) from the wishes and play-testing feedback of one human.
The developer documentation is in German: [docs/entwicklung.md](docs/entwicklung.md).

Snake Puzzle is a fan project and is not affiliated with Tilt Five.
