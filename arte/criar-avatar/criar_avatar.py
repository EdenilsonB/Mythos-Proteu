"""Transforma uma imagem (de frente, olhos abertos, boca fechada, fundo verde) num avatar .proteu.

    python criar_avatar.py preparar <imagem>        confere a imagem; grava preparada.png e marcas.json, com uma sugestão
    python criar_avatar.py conferir                 grava conferir.png: o rosto ampliado, com as marcas e uma régua
    python criar_avatar.py gerar "<nome>"           grava <nome>.proteu e prova.png

Usa numpy, opencv e pillow. Trabalha na pasta atual. As instruções completas estão em INSTRUCOES.md.

marcas.json, em pixels de preparada.png, [x, y]:
    "olhos": o da esquerda da imagem e o da direita; cada um com canto esquerdo, meio da pálpebra de cima, canto direito, meio da de baixo
    "boca": canto esquerdo, meio da linha entre os lábios, canto direito
    "nariz": onde o nariz termina embaixo, no meio
    "queixo": a ponta do queixo (com barba, onde ela termina)
"""
import copy
import io
import json
import pathlib
import re
import sys
import zipfile

import cv2
import numpy as np
from PIL import Image, ImageDraw

MAIOR, MENOR = 1254, 740
BOCAS = {'A': [5, 10, 15, 20, 25, 30, 35, 40], 'E': [4, 7, 10, 13, 16], 'O': [9, 16, 23, 30, 37, 43], 'U': [6, 11, 16, 20]}   # para boca de 180
LARGURA = {'A': 1, 'E': 1.1, 'O': .68, 'U': .46}


def bola(n):
    n = max(1, int(round(n)))
    return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (n | 1, n | 1))


def suave(m, s):
    return cv2.GaussianBlur(np.asarray(m, np.float32), (0, 0), s)


def sobe(v, a, b):
    p = np.clip((v - a) / (b - a), 0, 1)
    return p * p * (3 - 2 * p)


def mistura(a, b, m):
    return a * (1 - m[..., None]) + b * m[..., None]


def cor_em(im, m):
    return np.median(im[m], 0) if m.any() else np.array((200, 150, 120), np.float32)


class Rosto:
    def __init__(self, im, marcas):
        self.T = T = im.shape[0]
        self.Y, self.X = np.mgrid[:T, :T].astype(np.float32)
        self.ox = self.oy = 0
        p = {k: np.asarray(v, np.float64) for k, v in marcas.items()}
        self.olhos, self.boca, self.nariz, self.queixo = p['olhos'], p['boca'], p['nariz'], p['queixo']
        self.c = float((self.boca[0, 0] + self.boca[2, 0]) / 2)
        self.y0 = float(self.boca[1, 1])
        self.metade = float(self.boca[2, 0] - self.boca[0, 0]) / 2
        self.olho_y = float(self.olhos[:, :, 1].mean())
        self.s = float(self.queixo[1] - self.olho_y) / 333        # tamanho do rosto em relação ao do primeiro avatar
        self.alfa, self.im = self.recortar(im)
        self.luz = self.im.mean(2)
        X, Y = self.X, self.Y
        self.pele = cor_em(self.im, (np.abs(X - self.c) < 60 * self.s) & (np.abs(Y - (self.olho_y + self.nariz[1]) / 2) < 12 * self.s))
        self.claro = float(self.pele.mean())

    # ---- recorte

    def recortar(self, im):
        """O fundo é a cor dos cantos de cima; quanto de verde sobra em cada ponto diz quanto dele é fundo."""
        canto = np.r_[im[:40, :40].reshape(-1, 3), im[:40, -40:].reshape(-1, 3)]
        fundo = np.median(canto, 0)
        verde = im[..., 1] - np.maximum(im[..., 0], im[..., 2])
        cheio = float(fundo[1] - max(fundo[0], fundo[2]))
        if cheio < 90:
            raise SystemExit('O fundo da imagem precisa ser verde liso.')
        a = 1 - np.clip((verde - 6) / (cheio * .9 - 6), 0, 1)
        cor = (im - (1 - a[..., None]) * fundo) / np.maximum(a, .12)[..., None]
        firme = (a > .9).astype(np.float32)                       # na beira transparente, a cor é a de dentro
        perto = suave(im * firme[..., None], 3) / np.maximum(suave(firme, 3), 1e-3)[..., None]
        cor = mistura(cor, perto, np.clip((.6 - a) / .4, 0, 1) * (suave(firme, 3) > .01))
        cor = np.clip(cor, 0, 255)
        cor[..., 1] = np.minimum(cor[..., 1], np.maximum(cor[..., 0], cor[..., 2]) + 2)
        beira = suave(cv2.dilate((a < .97).astype(np.uint8), bola(7)), 1.5)      # reflexo verde nos fios e no contorno
        cor[..., 1] = np.minimum(cor[..., 1], cor[..., 1] * (1 - beira) + (cor[..., 0] * .55 + cor[..., 2] * .45) * beira)
        _, rot, st, _ = cv2.connectedComponentsWithStats((a > .15).astype(np.uint8))
        maior = (rot == 1 + st[1:, 4].argmax()).astype(np.uint8)
        a = a * (cv2.dilate(maior, bola(5)) > 0)
        return a.astype(np.float32), cor.astype(np.float32)

    # ---- ferramentas

    def parte(self, x0, y0, x1, y1):
        """O mesmo rosto, só com um pedaço da imagem: as contas ficam rápidas. As coordenadas continuam as da imagem inteira."""
        x0, y0, x1, y1 = max(0, int(x0)), max(0, int(y0)), min(self.T, int(x1)), min(self.T, int(y1))
        novo = copy.copy(self)
        corta = lambda v: v[y0:y1, x0:x1] if isinstance(v, np.ndarray) and v.shape[:2] == (self.T, self.T) else v
        for nome, valor in vars(self).items():
            setattr(novo, nome, type(valor)(map(corta, valor)) if isinstance(valor, (list, tuple)) else corta(valor))
        novo.ox, novo.oy = x0, y0
        return novo

    def mover(self, v, x, y):
        return cv2.remap(v, (x - self.ox).astype(np.float32), (y - self.oy).astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)

    def desenhar(self, pontos, grosso=0):
        e, (A, L) = 4, self.X.shape
        p = np.asarray(pontos, np.float64) - (self.ox, self.oy)
        x0, y0 = np.maximum(np.floor(p.min(0)).astype(int) - 12, 0)
        x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int) + 13, (L, A))
        q = np.zeros(((y1 - y0) * e, (x1 - x0) * e), np.uint8)
        p = [((p - (x0, y0) + .5) * e).round().astype(np.int32)]
        if grosso:
            cv2.polylines(q, p, False, 255, max(1, round(grosso * e)), cv2.LINE_AA)
        else:
            cv2.fillPoly(q, p, 255)
        m = np.zeros((A, L), np.float32)
        m[y0:y1, x0:x1] = cv2.resize(q, (x1 - x0, y1 - y0), interpolation=cv2.INTER_AREA) / 255
        return m

    def tampar(self, im, area, usar, tamanhos, borda=1.5):
        """No lugar da área, a pele de volta, em degradê."""
        fora = ((area < .02) & usar).astype(np.float32)
        nova, falta = np.zeros_like(im), np.ones(area.shape, np.float32)
        for n, s in enumerate(tamanhos):
            peso = suave(fora, s)
            q = (np.clip(peso / .15, 0, 1) if n < len(tamanhos) - 1 else 1) * falta
            nova += suave(im * fora[..., None], s) / np.maximum(peso, 1e-5)[..., None] * q[..., None]
            falta = falta - q
        return mistura(im, suave(nova, tamanhos[0] * .6), np.clip(suave(cv2.dilate(area.astype(np.float32), bola(3)), borda), 0, 1))

    def eh_pele(self, im, folga=.62):
        """Nem pelo, nem olho, nem lábio: a claridade e o tom são os da pele."""
        luz = im.mean(2)
        tom = lambda v: (v[..., 0] - v[..., 1]) / np.maximum(v[..., 0], 1)
        return (luz > self.claro * folga) & (np.abs(tom(im) - tom(self.pele)) < .13) & (self.alfa > .99)

    # ---- sobrancelhas

    def sobrancelhas(self, im):
        X, Y, s = self.X, self.Y, self.s
        achadas, achou = np.zeros((self.T, self.T), np.uint8), []
        self.guardar = achadas.copy()
        for olho in self.olhos:
            x0, x1 = olho[:, 0].min(), olho[:, 0].max()
            alto, w = olho[1, 1], x1 - x0
            tx, cima, baixo = self.contorno(olho)
            globo = self.desenhar(np.r_[np.c_[tx, cima], np.c_[tx, baixo][::-1]]) > .3
            longe = cv2.dilate(globo.astype(np.uint8), bola(.2 * w)) == 0
            lados = (X > x0 - .45 * w) & (X < x1 + .45 * w) & (Y > alto - .95 * w)
            tudo = ((im.mean(2) < self.claro * .5) & lados & (Y < alto + .1 * w) & longe).astype(np.uint8)
            caixa = lados & (Y < alto - .16 * w)
            escuro = tudo * caixa
            borda = caixa & (cv2.erode(caixa.astype(np.uint8), bola(5)) == 0) & (Y < alto - .3 * w)
            # O cabelo pode encostar nela: corta as ligações finas até sobrar uma peça que não chega à borda da caixa.
            escolha = None
            for n in (3, 7, 11, 15, 19, 25):
                aberto = cv2.morphologyEx(escuro, cv2.MORPH_OPEN, bola(n * s))
                _, rot, st, meio = cv2.connectedComponentsWithStats(aberto)
                servem = [i for i in range(1, len(st)) if st[i, 2] > .4 * w and abs(meio[i][0] - (x0 + x1) / 2) < .4 * w]
                soltas = [i for i in servem if not (borda & (rot == i)).any()]
                if soltas or servem and escolha is None:
                    peca = (rot == max(soltas or servem, key=lambda i: st[i, 4])).astype(np.uint8)
                    escolha = peca, cv2.dilate(((aberto > 0) & (peca == 0)).astype(np.uint8), bola(n * s)), n
                if soltas:
                    break
            if escolha:
                peca, outras, n = escolha
                achadas |= cv2.dilate(peca, bola((n + 2) * s)) & tudo & (1 - outras)
                self.guardar |= cv2.dilate(peca, bola((n + 6) * s)) * longe
            achou.append(bool(soltas))
        perto = np.clip(suave(cv2.dilate(achadas, bola(9 * s)), 1.2), 0, 1)
        self.sem_sobrancelha = not all(achou)
        if self.sem_sobrancelha:                      # encostam no cabelo: ficam na imagem, paradas
            nada = np.zeros_like(self.alfa)
            nada[int(self.olho_y), int(self.c)] = .01
            return im, im, nada
        self.guardar[:] = 0
        # Os cachos que passam perto não são dela: ficam inteiros na imagem.
        resto = ((im.mean(2) < self.claro * .62) & (cv2.dilate(achadas, bola(5 * s)) == 0)).astype(np.uint8)
        _, rot, st, _ = cv2.connectedComponentsWithStats(resto)
        cabelo = (np.where(st[:, 4] > 250 * s * s, 1, 0).astype(np.uint8)[rot] * resto)
        cabelo = cv2.dilate(cabelo, bola(4 * s)) & (1 - cv2.dilate(achadas, bola(2)))
        k = np.clip((self.claro * .72 - im.mean(2)) / (self.claro * .3), 0, 1) * (cv2.dilate(achadas, bola(9 * s)) > 0) * (cabelo == 0)
        area = cv2.dilate((k > .05).astype(np.uint8), bola(9 * s)) & (1 - cabelo)
        sem = self.tampar(im, area.astype(np.float32), self.eh_pele(im), (5 * s, 10 * s, 20 * s, 40 * s))
        # Na borda, a cor é a dos próprios pelos.
        miolo = (k > .85).astype(np.float32)
        dentro = suave(im * miolo[..., None], 2.5) / np.maximum(suave(miolo, 2.5), 1e-3)[..., None]
        cor = mistura(im, dentro, 1 - miolo)
        return sem, cor, k * perto

    # ---- boca

    def preparar_boca(self, im):
        """Separa o bigode e deixa o rosto sem ele nem a boca."""
        X, Y, s, c, m = self.X, self.Y, self.s, self.c, self.metade
        d = X - c
        lado = self.boca[[0, 2], 1].mean()
        curva = self.y0 - (self.y0 - lado) * np.clip(np.abs(d) / m, 0, 1.15) ** 2
        self.linha = curva
        pele = self.eh_pele(im)
        tom = suave((im[..., 0] - im[..., 1]) / np.maximum(im[..., 0], 1), 1)
        # Pelos entre o nariz e a boca, e dos lados dela.
        fora = sobe(np.abs(d), m * .78, m * 1.05)
        # Embaixo os fios terminam desencontrados, e não num corte.
        fio = suave(np.random.default_rng(5).normal(0, 1, (1, self.T)), 1.3) * 9 * s
        baixo = (curva - 5 * s) * (1 - fora) + (lado + 30 * s + fio) * fora
        faixa = np.clip((Y - self.nariz[1] + 7 * s) / (9 * s), 0, 1) * np.clip((baixo - Y) / (4 + 16 * s * fora) + .5, 0, 1)
        faixa = faixa * np.clip((m * 1.5 - np.abs(d)) / 8, 0, 1)
        base = (np.abs(d) < m * 1.06) & (np.abs(Y - curva) < 27 * s * np.clip(1.25 - (np.abs(d) / m) ** 2, .3, 1))
        lisa = self.tampar(im, np.maximum(base, faixa > 0).astype(np.float32), pele, (6 * s, 12 * s, 24 * s, 50 * s))
        lisa_luz = suave(lisa, 5).mean(2)
        pelos = np.clip((lisa_luz - im.mean(2) - self.claro * .16) / (self.claro * .3), 0, 1) * faixa
        # O risco da boca também é escuro, mas não é pelo.
        perto = np.clip(1.6 - np.abs(Y - curva) / (.05 * m), 0, 1) * (1 - sobe(np.abs(d), m * .97, m * 1.05))
        vermelho = np.clip((tom - .56) / .12, 0, 1) * np.clip(2 - np.abs(Y - curva) / (.08 * m), 0, 1)
        limpos = pelos * (1 - np.maximum(perto, vermelho))
        # No canto, o risco se mistura com os fios: ali entra um pedaço limpo do meio do bigode,
        # com a borda natural dele, descendo em curva até a ponta.
        cai = .17 * m * sobe(np.abs(d), m * .62, m * 1.2)
        do_meio = lambda v: self.mover(v, X - np.sign(d) * .44 * m, Y - cai)
        # Nunca mais largo do que o bigode da imagem.
        coluna = (limpos * (Y < lado + .1 * m)).sum(0) > .1 * m
        vai = np.abs(d[0])[coluna]
        vai = float(np.clip(np.percentile(vai, 99) if len(vai) else m, .9 * m, 1.4 * m))
        canto = sobe(np.abs(d), m * .62, m * .78) * (1 - sobe(np.abs(d), m * 1.14, m * 1.3)) * sobe(Y, lado - .24 * m, lado - .12 * m) * (1 - sobe(Y, lado + .2 * m, lado + .26 * m))
        cor_pelos = mistura(im, do_meio(im), canto)
        pelos = limpos * (1 - canto) + np.clip(do_meio(limpos), 0, 1) * canto * (1 - sobe(np.abs(d) - .25 * (Y - lado), vai + .02 * m, vai + .14 * m))
        # A barba cheia emenda no bigode: aí ele não estreita, para não abrir um vão entre os dois.
        fora_dele = (np.abs(d) > m * 1.32) & (np.abs(d) < m * 1.5) & (Y > lado - .1 * m) & (Y < lado + .25 * m)
        self.emenda = float(np.median(im.mean(2)[fora_dele])) < self.claro * .72
        self.tem_bigode = float((pelos > .5).sum()) > 500 * s * s
        # Lábios: o que é mais vermelho do que a pele em volta, perto da linha.
        tom_pele = (self.pele[0] - self.pele[1]) / self.pele[0]
        meio = np.abs(d) < m * .3
        coluna = np.array([np.median(tom[int(self.y0) + n, meio[0]]) for n in range(int(.6 * m))])
        lado_tom = np.median(tom[int(self.y0 + .05 * m):int(self.y0 + .5 * m), int(c + 1.25 * m):int(c + 1.45 * m)]) if not self.tem_bigode else tom_pele
        alto_tom = np.median(coluna[4:max(8, int(.12 * m))])
        passou = np.where(coluna[4:] < lado_tom + max(.02, (alto_tom - lado_tom) * .25))[0]
        self.grosso = float(np.clip(4 + passou[0] if len(passou) else .2 * m, .19 * m, .5 * m))
        y = Y - curva
        curto = np.clip(1.15 - (np.abs(d) / m) ** 2, 0, 1) ** .5
        labio_area = (np.abs(d) < m * 1.08) & (y > -np.maximum(.3 * m * curto, 7 * s)) & (y < np.maximum((self.grosso + 9 * s) * curto, 7 * s))
        labio_area &= (y < .1 * m) | (cv2.dilate((im.mean(2) < self.claro * .66).astype(np.uint8), bola(3)) == 0)
        if self.tem_bigode:
            # Onde os fios vão sumindo, a barba da imagem continua por baixo.
            peso = np.maximum(labio_area, (cv2.dilate((pelos > .04).astype(np.uint8), bola(7 * s)) > 0) * np.clip(suave(faixa, 2) * 1.3, 0, 1)
                              * (1 - sobe(np.abs(d), m * 1.08, m * 1.3) * self.emenda))
        else:
            pelos = pelos * 0
            # Sem barba, saem também a sombra embaixo do lábio e as covinhas dos cantos.
            cantos = (np.abs(np.abs(d) - m) < .24 * m) & (np.abs(Y - lado) < .2 * m)
            sombra = (d / (.75 * m)) ** 2 + ((y - self.grosso - .12 * m) / (.26 * m)) ** 2 < 1
            peso = np.maximum(labio_area, cantos | sombra)
        peso = peso.astype(np.float32)
        cheia = self.tampar(im, (peso > .02).astype(np.float32), pele, (6 * s, 12 * s, 24 * s, 50 * s), 2)
        self.sem_boca = mistura(im, cheia, np.clip(suave(cv2.dilate(peso, bola(5)), 2), 0, 1))
        self.bigode = (cor_pelos, pelos)
        self.labio = cor_em(im, meio & (y > .05 * m) & (y < max(.12 * m, self.grosso * .7)))
        # Lábio quase da cor da pele some quando a boca abre: garante um rosado.
        rosado = np.asarray(self.pele, np.float32) * np.array((.98, .8, .8), np.float32)
        self.labio = np.minimum(self.labio, rosado)
        fundos = np.linspace(.3, .85, 6)
        cores = np.array([cor_em(im, meio & (np.abs(y / self.grosso - f) < .1)) for f in fundos])
        self.tons = np.array([np.interp(np.linspace(0, 1, 64), fundos, cores[:, i]) for i in range(3)]).T.astype(np.float32)
        self.tons = (.45 * self.tons + .55 * self.labio * np.array((1, .95, .95))).astype(np.float32)
        self.tons = np.minimum(self.tons, rosado * np.array((1.02, 1.05, 1.05), np.float32))

    def falar(self, formato, h):
        X, Y, s, c, m, y0 = self.X, self.Y, self.s, self.c, self.metade, self.y0
        esc = m / 90
        h = h * esc
        k = min(1, h / (14 * esc))
        meia = m * .8 * LARGURA[formato]
        cima, baixo = max(self.grosso * .62, 9 * esc), max(self.grosso * .95, 13 * esc)
        topo = y0 - .2 * h
        meio = topo + h * .58
        d = X - c

        # O que está embaixo do lábio desce com ele; o queixo, um terço disso; o pescoço, nada.
        fim = topo + h + baixo
        solta = max(0, fim - (y0 + self.grosso)) + 2 * k * s
        queixo = .3 * h
        lado = 1 - sobe(np.abs(d), m * .75, m * 1.55)
        lado_boca = np.exp(-(np.abs(d) / (m * .85)) ** 4)
        base = y0 + self.grosso
        fonte = Y.copy()
        for _ in range(14):
            p = sobe(fonte, base + 8 * s, base + (self.queixo[1] - base) * .62)
            desce = (solta * lado_boca * (1 - p) + queixo * lado * p) * sobe(fonte, y0 - 4, base - 2)
            desce = desce * (1 - sobe(fonte, self.queixo[1] + 6 * s, self.queixo[1] + 95 * s))
            fonte = Y - desce
        saida = self.mover(self.sem_boca, X, fonte)

        # Os lábios são cheios no meio e afinam até os cantos; o de cima tem o arco do cupido.
        redondo = formato in 'OU'
        largo = meia + (8 if redondo else 6) * esc
        curva = lambda u, p, q: np.clip(1 - np.abs(u) ** p, 0, 1) ** q
        no_meio = lambda x: curva((x - c) / meia, 2.2, .5 if redondo else .62)
        por_fora = lambda x: curva((x - c) / largo, 2, .55 if redondo else .72)
        def arco(x):
            u = (x - c) / largo
            return cima * (.13 * np.exp(-((np.abs(u) - .24) / .13) ** 2) - .13 * np.exp(-(u / .11) ** 2))
        abre_cima, abre_baixo = lambda x: meio - (meio - topo) * no_meio(x), lambda x: meio + (topo + h - meio) * no_meio(x)
        borda_cima = lambda x: meio - (meio - topo + cima) * por_fora(x) - arco(x)
        borda_baixo = lambda x: meio + (topo + h + baixo - meio) * por_fora(x)
        def forma(r, a, b):
            x = c - r * np.cos(np.linspace(0, np.pi, 120))
            return self.desenhar(np.r_[np.c_[x, a(x)], np.c_[x, b(x)][::-1]])
        fora, dentro = forma(largo, borda_cima, borda_baixo), forma(meia, abre_cima, abre_baixo)
        # A sombra fica só embaixo do lábio de baixo.
        sombra = suave(np.roll(fora, int(6 * esc), 0), 5 * esc) * sobe(Y, meio, topo + h + baixo) * lado_boca
        saida = mistura(saida, saida * np.array((.86, .77, .75)), sombra * .14)
        eixo = X[0] if X.ndim == 2 else X
        desce = np.clip((Y - abre_baixo(eixo)) / np.maximum(borda_baixo(eixo) - abre_baixo(eixo), 1), 0, 1)
        desce = np.maximum(desce, .4 * sobe(np.abs(d), meia * .8, meia))
        sobe_ = np.clip((abre_cima(eixo) - Y) / np.maximum(abre_cima(eixo) - borda_cima(eixo), 1), 0, 1)
        sulcos = suave(np.random.default_rng(3).normal(0, 1, (1, X.shape[1])), 1.4 * esc)
        sulcos = 1 + .035 * sulcos / max(float(np.abs(sulcos).max()), 1e-6) * np.sin(np.pi * desce)
        luz = (.86 + .2 * np.maximum(np.sin(np.pi * np.clip(desce * 1.05 + .08, 0, 1)), 0) ** 1.3 - .05 * desce) * sulcos
        de_baixo = self.tons[(desce * 63).astype(int)] * luz[..., None]
        de_cima = self.labio * ((.76 + .16 * sobe_)[..., None] * np.array((1.03, .95, .95)))
        tom = mistura(de_cima, de_baixo, sobe(Y, meio - 8 * esc, meio + 8 * esc))
        saida = mistura(saida, np.clip(tom, 0, 255).astype(np.float32), suave(fora, 1.5 * esc))
        brilho = self.desenhar(np.c_[c + meia * .42 * np.cos(np.linspace(0, 6.28, 60)), topo + h + baixo * (.42 + .1 * np.sin(np.linspace(0, 6.28, 60)))])
        saida = mistura(saida, np.minimum(255, self.labio * 1.16).astype(np.float32), suave(brilho, 2.6 * esc) * .4)
        f = np.clip((Y - topo) / h, 0, 1)
        vao = np.array((74, 22, 24), np.float32) * (.5 + .5 * f)[..., None]
        if h > 12 * esc:
            vao = mistura(vao, np.array((196, 88, 84), np.float32), suave(((X - c) / (meia * .62)) ** 2 + ((Y - topo - h * 1.04) / (h * .38)) ** 2 < 1, 2))
        dente = {'A': min(10 * esc, .3 * h), 'E': min(7 * esc, .45 * h), 'O': min(5.5 * esc, .16 * h), 'U': 0}[formato]
        if dente > 1.2:
            u = np.clip(np.abs(d) / (meia * .82), 0, 1)
            vao = mistura(vao, np.array((240, 234, 228), np.float32), np.clip(topo + (dente + 1) * (1 - u ** 4) - Y + .5, 0, 1) * (u < 1))
        vao *= (.6 + .4 * sobe(Y, topo, topo + 5))[..., None]
        saida = mistura(saida, vao, suave(dentro, .7))
        if self.tem_bigode:
            quanto = (not self.emenda) * k * {'A': 0, 'E': 0, 'O': .1, 'U': .15}[formato]
            q, cai = d / (1 - quanto), 4 * s * k * (formato in 'OU')
            y = Y + .12 * h * np.exp(-(q / (m * .6)) ** 2) - cai * np.clip(np.abs(q) / (m * 1.4), 0, 1.1) ** 2
            mover = lambda v: self.mover(v, q + c, y)
            cor, a = self.bigode
            na = np.clip(mover(a), 0, 1)
            nc = np.clip(mover(cor * a[..., None]) / np.maximum(na, .02)[..., None], 0, 255)
            saida = mistura(saida, nc, na)
        return np.clip(saida, 0, 255)

    # ---- olhos

    def contorno(self, olho, n=60):
        """A pálpebra de cima e a de baixo, do canto esquerdo ao direito da imagem."""
        a, b = sorted((olho[0], olho[2]), key=lambda v: v[0])
        t = np.linspace(-1, 1, n)
        x = a[0] + (b[0] - a[0]) * (t + 1) / 2
        reta = a[1] + (b[1] - a[1]) * (t + 1) / 2
        arco = (1 - np.abs(t) ** 2.2) ** .75
        meio = (a[1] + b[1]) / 2
        return x, reta + (olho[1][1] - meio) * arco, reta + (olho[3][1] - meio) * arco

    def preparar_olhos(self, im):
        s, X, Y = self.s, self.X, self.Y
        self.globo = [self.desenhar(np.r_[np.c_[x, c], np.c_[x, b][::-1]]) for x, c, b in map(self.contorno, self.olhos)]
        area = np.zeros((self.T, self.T), np.float32)
        for g in self.globo:
            w = float(np.ptp(np.where(g > .3)[1]))
            perto = cv2.dilate((g > .3).astype(np.uint8), bola(.3 * w))
            # O contorno e os cílios vão junto: o que é escuro e toca o olho.
            escuro = cv2.dilate((g > .3).astype(np.uint8), bola(.8 * w)) & (im.mean(2) < self.claro * .72)
            _, rot = cv2.connectedComponents(((escuro > 0) | (g > .3)).astype(np.uint8))
            ligados = np.isin(rot, np.unique(rot[(g > .3)])) & (rot > 0) & (escuro > 0)
            if ligados[cv2.dilate((g > .3).astype(np.uint8), bola(.75 * w)) == 0].sum() > .5 * w:
                ligados &= cv2.dilate((g > .3).astype(np.uint8), bola(.5 * w)) > 0      # tocou o cabelo
            area = np.maximum(area, np.maximum(perto, cv2.dilate(ligados.astype(np.uint8), bola(9 * s))))
        area = area * (self.guardar == 0)
        self.sem_olhos = self.tampar(im, area, self.eh_pele(im, .7), (8 * s, 16 * s, 32 * s, 64 * s), 4 * s)
        self.area_olhos = np.clip(suave(cv2.dilate(area, bola(13 * s)), 3), 0, 1)

    def piscar(self, im, k):
        if k == 0:
            return im
        s, X, Y = self.s, self.X, self.Y
        traco_cor = (self.pele * (.24, .15, .14)).astype(np.float32)
        saida = im if k < .6 else self.sem_olhos
        for olho, g in zip(self.olhos, self.globo):
            x, cima, baixo = self.contorno(olho)
            cx, w = (x[0] + x[-1]) / 2, x[-1] - x[0]
            fx = np.linspace(cx - w * .5, cx + w * .5, 60)
            fy = olho[:, 1].mean() + w * .15 - w * .13 * ((fx - cx) / (w * .5)) ** 2
            lx, ly = x * (1 - k) + fx * k, cima * (1 - k) + fy * k
            if k < .6:
                area = self.desenhar(np.r_[[(x[0] - w * .6, olho[1, 1] - w)], [(x[0] - w * .6, ly[0])], np.c_[lx, ly], [(x[-1] + w * .6, ly[-1])],
                                           [(x[-1] + w * .6, olho[1, 1] - w)]])
                area = np.maximum(area, 1 - suave(cv2.dilate((g > .5).astype(np.uint8), bola(7 * s)), 1.2))
                saida = mistura(saida, self.sem_olhos, area * ((X < self.c) == (cx < self.c)))
            t = np.linspace(-1, 1, 60)
            g2 = (2.6 * s) * (1 - np.abs(t) ** 6) ** .5 + .3
            saida = mistura(saida, traco_cor, suave(self.desenhar(np.r_[np.c_[lx, ly - g2], np.c_[lx, ly + g2][::-1]]), .7) * .95)
        return saida

    # ---- tudo

    def camadas(self):
        X, Y, s, c, m = self.X, self.Y, self.s, self.c, self.metade
        cheia = (self.alfa > .99).astype(np.float32)
        sem, cor_sobr, k_sobr = self.sobrancelhas(self.im)
        self.preparar_boca(sem)
        self.preparar_olhos(sem)
        boca = (np.abs(X - c) < m * 1.62) & (Y > self.nariz[1] - 4 * s) & (Y < self.queixo[1] + 98 * s)
        boca = np.clip(suave(boca, 2.5), 0, 1) * cheia
        olhos = self.area_olhos * cheia
        saida = {'Base': (sem, self.alfa), 'Boca.Fechada': (sem, boca)}
        x0, x1, y0, y1 = c - m * 1.75, c + m * 1.75, self.nariz[1] - 20 * s, self.queixo[1] + 120 * s
        perto = self.parte(x0, y0, x1, y1)
        a, q = np.s_[perto.oy:perto.oy + perto.X.shape[0], perto.ox:perto.ox + perto.X.shape[1]], (perto.ox, perto.oy)
        for formato, alturas in BOCAS.items():
            for i, h in enumerate(alturas, 1):
                saida[f'Boca.{formato}.{i}'] = (perto.falar(formato, h), boca[a], *q)
        ys, xs = np.where(olhos > 0)
        perto = self.parte(xs.min() - 20, ys.min() - 20, xs.max() + 20, ys.max() + 20)
        a, q = np.s_[perto.oy:perto.oy + perto.X.shape[0], perto.ox:perto.ox + perto.X.shape[1]], (perto.ox, perto.oy)
        for nome, k in (('Aberto', 0), ('Meio', .45), ('Quase', .8), ('Fechado', 1)):
            saida['Olhos.' + nome] = (perto.piscar(sem[a], k), olhos[a], *q)
        saida['Sobrancelhas'] = (cor_sobr, k_sobr * (k_sobr > .008))
        return saida

    def movimento(self):
        s, q = self.s, float(self.queixo[1])
        return {'queixo': round(q), 'gola': round(min(self.T - 10, q + 161 * s)), 'eixo': [round(self.c), round(min(self.T, q + 93 * s))],
                'rosto': [round(self.c), round(q - 297 * s)], 'cabelo': [round(254 * s), round(398 * s)],
                'nuca': [round(q - 263 * s), round(q - 60 * s)]}


def gravar(rosto, camadas, destino, prova):
    lugares, prontas, png = {}, {}, {}
    for nome, (c, a, *lugar) in camadas.items():
        q = (np.dstack([c, a * 255]) + .5).clip(0, 255).astype(np.uint8)
        q[q[..., 3] == 0] = 0
        ys, xs = np.where(q[..., 3] > 0)
        x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
        b, (ox, oy), pedaco = io.BytesIO(), lugar or (0, 0), Image.fromarray(q[y0:y1, x0:x1])
        pedaco.save(b, 'PNG')
        png[nome], lugares[nome] = b.getvalue(), [ox + x0, oy + y0, x1 - x0, y1 - y0]
        prontas[nome] = Image.new('RGBA', (rosto.T, rosto.T))
        prontas[nome].paste(pedaco, (ox + x0, oy + y0))
    with zipfile.ZipFile(destino, 'w', zipfile.ZIP_STORED) as z:
        z.writestr('avatar.json', json.dumps({'formato': 1, 'nome': pathlib.Path(destino).stem}, ensure_ascii=False))
        z.writestr('camadas.json', json.dumps({'tamanho': rosto.T, 'movimento': rosto.movimento(), 'camadas': lugares}, indent=2))
        for nome, dados in png.items():
            z.writestr(nome + '.png', dados)
    if prova:
        folha = Image.new('RGB', (2000, 1500))
        poses = [('Fechada', 'Aberto', 0), ('A.3', 'Meio', 0), ('A.5', 'Quase', 0), ('A.8', 'Fechado', 5), ('E.2', 'Aberto', 2), ('E.5', 'Aberto', 4),
                 ('O.1', 'Aberto', 0), ('O.3', 'Aberto', 2), ('O.6', 'Aberto', 7), ('U.1', 'Aberto', 0), ('U.2', 'Aberto', 2), ('U.4', 'Meio', 4)]
        meio, r = (rosto.c, rosto.queixo[1] - 240 * rosto.s), 330 * rosto.s
        for i, (b, o, d) in enumerate(poses):
            q = Image.new('RGBA', (rosto.T, rosto.T), ((58, 74, 110), (255, 122, 89), (240, 240, 240))[i // 4] + (255,))
            for nome in ('Base', f'Boca.{b}', 'Olhos.' + o):
                q.alpha_composite(prontas[nome])
            q.alpha_composite(prontas['Sobrancelhas'].transform(q.size, Image.AFFINE, (1, 0, 0, 0, 1, d)))
            corte = q.crop(tuple(int(v) for v in (meio[0] - r, meio[1] - r, meio[0] + r, meio[1] + r)))
            folha.paste(corte.resize((500, 500), Image.LANCZOS).convert('RGB'), (i % 4 * 500, i // 4 * 500))
        folha.save(prova)


def sugerir(im):
    """Um primeiro palpite das marcas: acha o branco dos olhos e, daí, procura o resto onde costuma estar."""
    T = im.shape[0]
    Y, X = np.mgrid[:T, :T].astype(np.float32)
    luz, cores = im.mean(2), im.max(2) - im.min(2)
    pele = cv2.morphologyEx(((im[..., 0] > im[..., 1] * 1.12) & (im[..., 0] > im[..., 2] * 1.2) & (luz > 60)).astype(np.uint8), cv2.MORPH_OPEN, bola(7))
    branco = ((luz > 150) & (cores < 60)).astype(np.uint8)
    branco = cv2.morphologyEx(branco, cv2.MORPH_CLOSE, bola(T * .012))
    _, _, st, meio = cv2.connectedComponentsWithStats(branco)
    pecas = []
    for i in range(1, len(st)):
        x, y, w, a, area = st[i]
        volta = pele[max(0, y - a):y + 2 * a, max(0, x - w):x + 2 * w]
        if area > (T * .012) ** 2 and w < T * .2 and a < T * .2 and .12 * T < y < .75 * T and volta.mean() > .3:
            pecas.append((x, y, x + w, y + a, area))
    melhor = None
    for i, e in enumerate(pecas):
        for d in pecas[i + 1:]:
            e1, d1 = (e, d) if e[0] < d[0] else (d, e)
            ce, cd = (e1[0] + e1[2]) / 2, (d1[0] + d1[2]) / 2
            dist, desnivel = cd - ce, abs((e1[1] + e1[3]) - (d1[1] + d1[3])) / 2
            if .08 * T < dist < .35 * T and desnivel < .03 * T:
                # Os dois lados do branco de um olho também formam um par: prefere os mais de fora.
                nota = min(e[4], d[4]) * dist / (1 + desnivel) / (1 + abs((ce + cd) / 2 - T / 2) / T * 6)
                if melhor is None or nota > melhor[0]:
                    melhor = nota, e1, d1
    if melhor is None:
        return None
    eixo = (melhor[1][0] + melhor[2][2]) / 2
    olhos = []
    for lado in (-1, 1):
        base = melhor[1] if lado < 0 else melhor[2]
        cy = (base[1] + base[3]) / 2
        juntos = [p for p in pecas if abs((p[1] + p[3]) / 2 - cy) < .03 * T and ((p[0] + p[2]) / 2 - eixo) * lado > .02 * T
                  and abs((p[0] + p[2]) / 2 - (base[0] + base[2]) / 2) < .09 * T]
        x0, x1 = min(p[0] for p in juntos), max(p[2] for p in juntos)
        y0, y1 = min(p[1] for p in juntos), max(p[3] for p in juntos)
        olhos.append([x0, y0, x1, y1])
    # Os dois têm o mesmo tamanho: usa o maior dos dois, espelhado.
    larg = max(o[2] - o[0] for o in olhos)
    (e, d), alto = olhos, larg * .03
    e[0], d[2] = min(e[0], e[2] - larg), max(d[2], d[0] + larg)
    marcas = {'olhos': []}
    for n, (x0, y0, x1, y1) in enumerate(olhos):
        canto = y1 - (y1 - y0) * .32
        marcas['olhos'].append([[x0 - 1, canto], [(x0 + x1) / 2, y0 - alto], [x1 + 1, canto], [(x0 + x1) / 2, y1 + 1]])
    c = (e[0] + d[2]) / 2
    D = (d[0] + d[2] - e[0] - e[2]) / 2
    ey = (e[1] + e[3] + d[1] + d[3]) / 4

    faixa = np.abs(X[0] - c) < .13 * D
    linhas = im[:, faixa].mean(1)
    alisar = lambda v, n: np.convolve(np.pad(v, 60, 'edge'), np.exp(-.5 * (np.arange(-60, 61) / n) ** 2) / (n * 2.5066), 'valid')
    claro = alisar(linhas.mean(1), 1.2)
    # A linha entre os lábios é o risco escuro mais contínuo embaixo dos olhos.
    cinza = suave(im.mean(2), 1)
    h = max(4, int(round(.035 * D)))
    colunas = cinza[:, np.abs(X[0] - c) < .2 * D]
    risco = np.minimum(np.roll(colunas, h, 0), np.roll(colunas, -h, 0)) - colunas
    risco = cv2.dilate(risco.astype(np.float32), np.ones((5, 1), np.uint8))
    a, b = int(ey + .58 * D), int(ey + 1.25 * D)
    faixa = np.percentile(risco[a:b], 25, axis=1)
    y = a + int(np.argmax(faixa))
    boca = y - 3 + int(np.argmin(claro[y - 3:y + 4]))
    # Do meio para os cantos, segue a linha escura entre os lábios.
    pontas = []
    for lado in (-1, 1):
        y, falhas, fim = float(boca), 0, None
        for n in range(3, int(.66 * D)):
            x = int(round(c + lado * n))
            j = int(round(y))
            k = j - 3 + int(np.argmin(cinza[j - 3:j + 4, x]))
            fundo = min(cinza[k - 7, x], cinza[k + 7, x]) - cinza[k, x]
            falhas = 0 if fundo > 7 else falhas + 1
            if falhas == 0:
                y, fim = y * .6 + k * .4, (n, k)
            if falhas > 7:
                break
        pontas.append(fim if fim and .28 * D < fim[0] < .62 * D else None)
    certas = [p for p in pontas if p] or [(.46 * D, boca - .05 * D)]
    n, y = np.mean([p[0] for p in certas]), np.mean([p[1] for p in certas])
    marcas['boca'] = [[c - n, y], [c, boca], [c + n, y]]
    marcas['nariz'] = [c, boca - .27 * (boca - ey)]
    a, b = int(boca + .36 * D), min(T - 12, int(boca + 1.05 * D))
    degrau = np.array([abs(claro[y - 6:y].mean() - claro[y:y + 6].mean()) for y in range(a, b)])
    marcas['queixo'] = [c, a + int(np.argmax(degrau))]
    return {k: np.round(np.asarray(v, float), 1).tolist() for k, v in marcas.items()}


def preparar(imagem):
    im = Image.open(imagem).convert('RGB')
    l, a = im.size
    lado = min(l, a)
    if l != a:                                      # em pé, fica com o alto; deitada, com o meio
        im = im.crop(((l - lado) // 2, 0, (l - lado) // 2 + lado, lado))
        print(f'AVISO: a imagem era {l}x{a} e foi cortada num quadrado. Confira se nada importante saiu.')
    if lado < MENOR:
        raise SystemExit(f'ERRO: a imagem tem {lado} px de lado; precisa de {MENOR} ou mais. Gere de novo, maior.')
    if lado > MAIOR:
        im = im.resize((MAIOR, MAIOR), Image.LANCZOS)
    dados = np.asarray(im).astype(np.float32)
    n = len(dados) // 25
    cantos = [dados[:n, :n].reshape(-1, 3), dados[:n, -n:].reshape(-1, 3)]
    for q in cantos:
        if np.median(q[:, 1] - np.maximum(q[:, 0], q[:, 2])) < 90 or q.std(0).max() > 25:
            raise SystemExit('ERRO: o fundo não é verde liso (#00FF00). Gere a imagem de novo com esse fundo.')
    verde = dados[..., 1] - np.maximum(dados[..., 0], dados[..., 2]) > 90
    if not verde[:3].mean() > .97:
        print('AVISO: o cabelo encosta na borda de cima. O ideal é ter espaço livre acima dele.')
    im.save('preparada.png')
    marcas = sugerir(dados)
    if marcas is None:
        print('AVISO: não achei os olhos. Escreva marcas.json à mão, olhando a imagem.')
        L = len(dados)
        marcas = {'olhos': [[[.38 * L, .4 * L], [.43 * L, .37 * L], [.47 * L, .4 * L], [.43 * L, .42 * L]],
                            [[.53 * L, .4 * L], [.57 * L, .37 * L], [.62 * L, .4 * L], [.57 * L, .42 * L]]],
                  'boca': [[.43 * L, .54 * L], [.5 * L, .55 * L], [.57 * L, .54 * L]], 'nariz': [.5 * L, .5 * L], 'queixo': [.5 * L, .68 * L]}
    pathlib.Path('marcas.json').write_text(json.dumps(marcas, indent=1), encoding='utf-8')
    print(f'preparada.png: {len(dados)}x{len(dados)}\nmarcas.json, a conferir:\n{json.dumps(marcas)}')
    conferir()


def ler_marcas(lado):
    m = {k: np.asarray(v, float) for k, v in json.loads(pathlib.Path('marcas.json').read_text(encoding='utf-8')).items()}
    formas = {'olhos': (2, 4, 2), 'boca': (3, 2), 'nariz': (2,), 'queixo': (2,)}
    for nome, forma in formas.items():
        if nome not in m or m[nome].shape != forma:
            raise SystemExit(f'ERRO: "{nome}" em marcas.json está faltando ou com a quantidade errada de pontos.')
        if m[nome].min() < 0 or m[nome].max() >= lado:
            raise SystemExit(f'ERRO: "{nome}" tem ponto fora da imagem.')
    (e, d), b = m['olhos'], m['boca']
    certo = (e[0, 0] < e[1, 0] < e[2, 0] < d[0, 0] < d[1, 0] < d[2, 0] and all(o[1, 1] < o[3, 1] for o in (e, d)) and b[0, 0] < b[1, 0] < b[2, 0]
             and max(e[3, 1], d[3, 1]) < m['nariz'][1] < b[1, 1] < m['queixo'][1])
    if not certo:
        raise SystemExit('ERRO: as marcas estão fora de ordem. De cima para baixo: olhos, nariz, boca, queixo. Em cada olho e na boca, da esquerda para a direita.')
    return m


def conferir():
    im = Image.open('preparada.png').convert('RGB')
    m = ler_marcas(im.width)
    x0, x1 = m['olhos'][0, 0, 0], m['olhos'][1, 2, 0]
    folga = (x1 - x0) * .3
    y0, y1 = m['olhos'][:, 1, 1].min() - folga, m['queixo'][1] + folga
    lado = max(x1 - x0 + 2 * folga, y1 - y0)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    x0, y0 = int(cx - lado / 2), int(cy - lado / 2)
    k = 1200 / lado
    q = im.crop((x0, y0, int(x0 + lado), int(y0 + lado))).resize((1200, 1200), Image.LANCZOS)
    r = ImageDraw.Draw(q)
    for v in range(0, im.width, 50):                # régua, em px de preparada.png
        for eixo, o in ((0, x0), (1, y0)):
            p = (v - o) * k
            if 0 <= p < 1200:
                r.line([(p, 0), (p, 1200)] if eixo == 0 else [(0, p), (1200, p)], fill=(90, 90, 90), width=1)
                r.text((p + 3, 2) if eixo == 0 else (3, p + 2), str(v), fill=(255, 255, 0), stroke_width=2, stroke_fill=(0, 0, 0))
    t = lambda p: ((p[0] - x0) * k, (p[1] - y0) * k)
    for nome, cor in (('olhos', (0, 255, 255)), ('boca', (255, 0, 255)), ('nariz', (255, 255, 0)), ('queixo', (255, 140, 0))):
        for p in m[nome].reshape(-1, 2):
            x, y = t(p)
            r.ellipse((x - 6, y - 6, x + 6, y + 6), outline=(0, 0, 0), width=5)
            r.ellipse((x - 5, y - 5, x + 5, y + 5), outline=cor, width=3)
    q.save('conferir.png')
    print('conferir.png: olhos em ciano, nariz em amarelo, boca em rosa, queixo em laranja.')


def gerar(nome):
    nome = re.sub(r'[^\w ()-]', ' ', nome).strip()[:40] or 'meu avatar'
    im = Image.open('preparada.png').convert('RGB')
    rosto = Rosto(np.asarray(im).astype(np.float32), {k: v.tolist() for k, v in ler_marcas(im.width).items()})
    camadas = rosto.camadas()
    if rosto.sem_sobrancelha:
        print('AVISO: as sobrancelhas encostam no cabelo ou não foram achadas; elas vão ficar paradas. O resto funciona normalmente.')
    gravar(rosto, camadas, nome + '.proteu', 'prova.png')
    print(f'Pronto: {nome}.proteu. Confira prova.png antes de entregar.')


if __name__ == '__main__':
    acoes = {'preparar': preparar, 'conferir': conferir, 'gerar': gerar}
    if len(sys.argv) < 2 or sys.argv[1] not in acoes:
        raise SystemExit(__doc__)
    acoes[sys.argv[1]](*sys.argv[2:])
