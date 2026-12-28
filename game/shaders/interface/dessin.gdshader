// Le dessin au crayon d'un bâtiment, derrière sa fiche : les couleurs sont inversées. Le papier devient transparent (on voit
// le panneau), les traits deviennent clairs, et le dessin s'efface vers le haut. Les réglages viennent de UiTheme.
shader_type canvas_item;

uniform vec4 ink : source_color = vec4(1.0);  // la couleur des traits
uniform float opacity = 0.35;                 // leur force
uniform float fade_end = 0.45;                 // où le fondu finit : invisible en haut du dessin (0), plein à partir d'ici
uniform float paper = 0.15;                   // plus clair que cela : du papier (certains dessins ont un fond gris)
uniform float full_ink = 0.75;                // plus sombre que cela : un trait plein

void fragment() {
	float dark = 1.0 - dot(texture(TEXTURE, UV).rgb, vec3(0.299, 0.587, 0.114));
	float line = smoothstep(paper, full_ink, dark);
	COLOR = vec4(ink.rgb, line * opacity * smoothstep(0.0, fade_end, UV.y));
}
