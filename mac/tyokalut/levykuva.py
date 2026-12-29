# dmgbuildin asetukset: ikkuna, jossa Kuiskain raahataan nuolen suuntaan Applications-kansioon.
import os
files = ['rakennettu/Kuiskain.app']; symlinks = {'Applications': '/Applications'}
filesystem = 'APFS'; format = 'UDRW'      # HFS+ ja UDZO yhdessä tuottavat macOS 26.5:ssä rikkinäisen levykuvan
background = 'resurssit/levykuva.tiff'; window_rect = ((200, 200), (600, 408)); default_view = 'icon-view'; icon_size = 112; text_size = 13
icon_locations = {'Kuiskain.app': (150, 200), 'Applications': (450, 200)}
show_status_bar = show_tab_view = show_toolbar = show_pathbar = show_sidebar = False
