# Zeus Pro Suite (não oficial)

Programa não oficial para controlar o headset **Redragon Zeus Pro / H510‑PRO**
(o dongle `VID:PID 040B:0897`) no Windows: volume, microfone, modos de som e
um equalizador completo, tudo por atalhos de teclado — já que o fabricante
não disponibiliza um software de configuração para esse modelo.

![Tela principal do Zeus Pro](assets/screenshot-geral.png)

Feito por Claude (Anthropic) e SlimShady-Fan.

## Funcionalidades

- Volume e microfone (sliders, mudo)
- Equalizador de 10 bandas (31 Hz – 16 kHz) com reforços de graves, brilho e
  clareza de voz, perfis salvos/importados em arquivo
- Modos prontos: jogo (passos/ambiente), música, chamada
- Teste de som (esquerdo / direito / ambos)
- Atalhos de teclado globais, configuráveis em `zeus.ini`
- Ícone na bandeja do sistema, inicia minimizado, abre com o Windows (opcional)
- Tudo via linha de comando também (`ZeusPro.exe mudo`, `jogo`, `status`, etc.)

O equalizador depende do [Equalizer APO](https://sourceforge.net/projects/equalizerapo/)
(x64), que o instalador já baixa e abre pra você.

> **Bateria e status de conexão do fone não são lidos.** O dongle não expõe
> esses dados nos testes que fizemos — veja [docs/LIMITACOES.md](docs/LIMITACOES.md).

## Instalação

1. Baixe o instalador na aba **[Releases](../../releases/latest)**:
   `ZeusProSuite-Setup-x.y.z.exe`.
2. Rode o instalador. O Windows deve avisar que é de um editor desconhecido
   (o programa não tem assinatura digital) — clique em **Mais informações →
   Executar assim mesmo**.
3. Na etapa do Equalizer APO, marque o seu fone/headset na lista de
   dispositivos quando o instalador dele abrir, e reinicie o PC quando pedir.
4. Abra o Zeus Pro pelo menu Iniciar ou pelo atalho na área de trabalho.

Veja todos os detalhes, atalhos padrão e como editar `zeus.ini` em
[docs/USO.md](docs/USO.md).

## Compilando a partir do código-fonte

Não há dependências além do próprio Windows (.NET Framework/SDK) ou, no Linux,
do Mono:

```bash
mcs -target:winexe -platform:anycpu -sdk:4.5 -codepage:utf8 \
  -r:System.Windows.Forms.dll -r:System.Drawing.dll \
  -win32icon:assets/icon.ico \
  -resource:assets/icon.ico,ZeusPro.icon.ico \
  -resource:assets/titulo-zeuspro.png,ZeusPro.title.png \
  -out:ZeusPro.exe src/ZeusPro.cs
```

Para gerar o instalador (precisa do [NSIS](https://nsis.sourceforge.io/)):

```bash
cd installer
makensis setup.nsi
```

## Créditos e licenças

- Código do Zeus Pro: licença [MIT](LICENSE).
- Ícone do dragão: *"Dragon head"* por [Lorc](http://lorcblog.blogspot.com),
  via [game-icons.net](https://game-icons.net), licença
  [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) (recolorido).
- Fonte do título "ZEUS PRO": [Cinzel Decorative](https://github.com/google/fonts/tree/main/ofl/cinzeldecorative),
  de Natanael Gama, licença [SIL Open Font License 1.1](https://openfontlicense.org/).
- [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) é um projeto
  de terceiros (Jonas Thedering), separado, com sua própria licença — o
  instalador apenas baixa a versão oficial do site do projeto.

## Avisos

- Projeto **não afiliado** à Redragon nem à Equalizer APO.
- Sem garantia nenhuma — use por sua conta e risco.
- O instalador não é assinado digitalmente, então o Windows SmartScreen avisa
  ao abrir; isso é esperado para um projeto pessoal como este.
