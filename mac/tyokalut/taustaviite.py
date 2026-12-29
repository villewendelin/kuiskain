# Vaihtaa levykuvan .DS_Storen taustaviittauksen (pBBk) macOS:n omaan muotoon: taustaviite.py <.DS_Store> <viite>
import sys
from ds_store import DSStore
from ds_store.store import DSStoreEntry

with DSStore.open(sys.argv[1], 'r+') as d:
    d.delete('.', 'pBBk')
    d.insert(DSStoreEntry('.', b'pBBk', 'blob', open(sys.argv[2], 'rb').read()))
