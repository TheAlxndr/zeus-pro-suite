# Como usar

## Atalhos padrão (globais, funcionam com o programa minimizado)

| Atalho | Ação |
|---|---|
| Ctrl+Alt+Shift+Seta para cima | Volume + |
| Ctrl+Alt+Shift+Seta para baixo | Volume − |
| Ctrl+Alt+Shift+S | Mudo (som) |
| Ctrl+Alt+Shift+M | Mudo (microfone) |
| Ctrl+Alt+Shift+H | Usar o fone como padrão |
| Ctrl+Alt+Shift+1 | Modo jogo (passos) |
| Ctrl+Alt+Shift+2 | Modo música |
| Ctrl+Alt+Shift+3 | Modo chamada |
| Ctrl+Alt+Shift+4 | Modo jogo (ambiente) |
| Ctrl+Alt+Shift+0 | Zerar equalizador |
| Ctrl+Alt+Shift+I | Mostrar status (balão na bandeja) |

Para trocar algum atalho, edite `zeus.ini` (fica na mesma pasta do
`ZeusPro.exe`) nas linhas `atalho_*`, e reabra o programa.

## Linha de comando

```
ZeusPro.exe volume+
ZeusPro.exe volume-
ZeusPro.exe mudo
ZeusPro.exe mic
ZeusPro.exe padrao
ZeusPro.exe jogo
ZeusPro.exe musica
ZeusPro.exe chamada
ZeusPro.exe ambiente
ZeusPro.exe plano
ZeusPro.exe status
```

Útil para criar seu próprio atalho de teclado por fora (Propriedades do
atalho → Destino, acrescentando o argumento no final) ou amarrar num macro de
teclado/mouse.

## Equalizador

Precisa do [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)
instalado (o instalador do Zeus Pro já faz isso) com o seu fone marcado no
configurador dele (`Equalizer APO Configurator`, instalado junto). O Zeus Pro
escreve o `config.txt` do Equalizer APO sozinho quando você mexe nas bandas;
a versão anterior desse arquivo é guardada como
`config.txt.antes-do-zeus`.

## Iniciar com o Windows

Marque o botão "Iniciar com o Windows" na aba Geral. Isso cria uma entrada em
`HKEY_CURRENT_USER\...\Run`, sem precisar de administrador.
