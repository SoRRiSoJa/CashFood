"""Lê o PDF gerado e grava em que página cada título caiu, para o sumário da próxima passada."""
import json,re,os
O=os.path.dirname(os.path.abspath(__file__))+'/saida/'
pg=[re.sub(r'\s+',' ',x) for x in open(O+'p.txt').read().split('\f')]; toc=json.load(open(O+'toc.json')); out={}
cur=next(i for i,x in enumerate(pg) if re.match(r'\s*1 Introdução 1\.1',x))
for n,num,t in toc:
    k=next((i for i in range(cur,len(pg)) if f'{num} {t}' in pg[i]),None)
    if k is None: print('título não encontrado:',num,t); continue
    out[num]=k+1; cur=k
json.dump(out,open(O+'pag.json','w')); print(len(pg)-1,'páginas')
