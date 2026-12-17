---
name: writing-for-humans
description: Write and edit plain prose without AI tells.
disable-model-invocation: true
---

# Writing for humans

Write the way a careful person types: plain words, plain ASCII, the point first, every sentence about this project and no other. Readers spot machine prose by how densely its tells cluster, so remove every one you find.

Two passes: write to **Write**, then run **The check** over the draft before it goes out. When editing someone else's text, run only the check, and keep its meaning, facts and intended tone. Done when the check finds nothing outside code, commands, quotations and names. Those, and typography the user's own text or language needs, stay as they are.

## Write

- **Lead with the point.** The first sentence is the answer or the change; the text ends when the content does, on a fact or a next step.
- **Say what it does.** Name the mechanism, the number or the instruction: "a column rename fails the build", not "types that follow your schema". If a sentence could appear unchanged in another project's docs, it says nothing about this one: cut it.
- **Plain verbs, active voice**: is, has, uses, shows, with the actor named. "The compiler validates queries."
- **The plain word**: use, help, many, if, because, to.
- **Literal phrasing.** Write the literal phrase wherever a metaphor, aphorism or personified object would stand in for it: "a parameter worth varying", "the plan includes it".
- **One name per thing.** Pick a term and repeat it; a synonym makes the reader wonder whether it is a second thing.
- **State the claim directly.** Mention the contrast only when someone actually believed the other thing.
- **As many items as there are.** Two or four is fine; reach for three only when there are three.
- **Concrete over general**: a number, a name, a file, a date. Name the source of a claim, or leave the claim out.
- **Neutral tone**: no enthusiasm, flattery or praise of the question; importance shown by the facts, not asserted.
- **One idea per sentence, in whole sentences.** Split a sentence the reader has to backtrack through. Keep the articles and verbs, and spell out arrows and abbreviations: "The parser rejects a bad date, exits with code 2, and writes nothing."
- **Varied rhythm**: sentence and paragraph length follow the content.
- **Format for the destination.** Markdown only where it renders; plain text in commit messages, emails, chat posts and code comments. Headings in sentence case. Bold at most one term a section, and only one the reader must not miss. Lists for parallel items, sentences for reasoning.

## The check

### Characters

Search the draft for each, and replace:

| Find | Replace with |
|---|---|
| Em dash `—`, en dash `–` between words | A period or a comma first; a colon only before a list or example. A hyphen in ranges: `1-3`. |
| Curly quotes `“ ” ‘ ’` | Straight `"` and `'` |
| Ellipsis `…` | `...` |
| Symbols `→ ⇒ ≈ × ≥ ≤` | Words: "to", "about", "times", "at least". In technical text, ASCII: `->`, `x`, `>=`. |
| Emoji leading a heading or bullet (`✅ ❌ 🚀 💡 🔥`) | Nothing: the words carry the meaning |
| Invisible or unusual spaces (U+00A0, U+200B to U+200D, U+202F, U+2060, U+FEFF) | A normal space, or nothing |
| Markdown (`**bold**`, `###`, `- `) where it won't render | Plain text |

In a file, this lists every line that still holds one of them:

```sh
perl -CSD -ne 'print "$.: $_" if /[\x{2013}\x{2014}\x{2018}\x{2019}\x{201C}\x{201D}\x{2026}\x{2190}-\x{21FF}\x{2248}\x{00D7}\x{2264}\x{2265}\x{00A0}\x{200B}-\x{200D}\x{202F}\x{2060}\x{FEFF}\x{2600}-\x{27BF}\x{1F300}-\x{1FAFF}]/' FILE
```

### Words

Replace with the plain word, or cut:

| Find | Replace with |
|---|---|
| delve into, dive into | look at, cover |
| leverage, utilize | use |
| facilitate | help |
| numerous | many |
| boasts, features (meaning "has") | has |
| serves as, stands as, acts as, functions as | is |
| underscore, highlight, showcase (as verbs) | show |
| foster, cultivate, bolster, enhance, garner | build, help, improve, get, or the specific change |
| robust, seamless, comprehensive, holistic | what makes it so, or cut |
| crucial, pivotal, vital, key (as filler) | cut, or say why it matters |
| intricate, nuanced, multifaceted, interplay | name the parts |
| tapestry, landscape, realm, journey (abstract) | name the thing |
| substrate, bedrock, locus, nexus, vantage, vector (meaning "way") | base, way, or the concrete thing |
| paradigm, modality, primitive (noun), north star, flywheel, endgame | the concrete thing: approach, mode, building block, goal, last phase |
| surface ("API surface"), harness, scaffolding, wedge, ratchet (as metaphors) | the API, the tool, the setup, add, a limit that only tightens |
| testament to | shows |
| navigate (not about travel) | handle |
| meticulous, vibrant, rich, renowned, groundbreaking, enduring | cut |
| additionally, moreover, furthermore | also, or nothing |
| in order to, due to the fact that, in the event that | to, because, if |
| adverb propping a verb ("runs quickly", "significantly improves") | a stronger verb, or the number: "is fast", "cuts build time by 40%" |

### Phrases

Cut the whole phrase:

- **Openers**: "Great question!", "Certainly!", "Of course!", "Absolutely!", "You're absolutely right!", "I'd be happy to".
- **Closers**: "I hope this helps", "Let me know if you have any questions", "Feel free to", "In summary", "In conclusion", "Ultimately". A closing offer ("Would you like me to...?") stays only when the reader has a real choice to make.
- **Signposts**: "It's worth noting that", "It's important to note", "Let's dive in", "Let's break it down", "Here's the thing", "The key takeaway".
- **Inflated significance**: "plays a crucial role", "a testament to", "setting the stage for", "marks a significant shift", "in today's fast-paced world", "the ever-evolving landscape".
- **Generic conclusions**: "The future looks bright", "Exciting times ahead". End on a specific plan or fact.
- **Vague attribution**: "experts say", "studies show", "many believe", "observers note", with no named source.

### Constructions

Rewrite:

- **Negative parallelism**: "It's not X, it's Y", "not just X, but Y", "not only X but also Y". State Y.
- **Participial tails**: ", highlighting its importance", ", ensuring a smooth experience", ", reflecting a broader trend". Cut it, or make it a sentence with a fact in it.
- **Triads**: three adjectives or three parallel phrases in a row. Keep the ones that are true.
- **Question then answer**: "The result? A faster build." Write "The build is faster."
- **Connector colons**: a colon joining two clauses ("Coming from X: instead of A, you do B"). Write the point as its own sentence.
- **False ranges**: "from X to Y" where X and Y aren't ends of one scale. List the items.
- **Synonym cycling**: one thing called by three names in a paragraph. Pick one and repeat it.
- **Passive voice**: "is/are/was/were" plus a past participle ("queries are validated"). Name the actor, unless it is unknown or doesn't matter.
- **Mannered prose**: aphorisms ("wire it or delete it"), rhetorical fragments, personified code ("the plan holds it"), figurative verbs ("rides along", "stands on"). Write the literal phrase.
- **Over-compression**: dropped articles, verbless fragments, `->` and abbreviations in prose ("Parser rejects bad date -> exit 2, no write"). Write the whole sentence.
- **Bold-label bullets** ("**Speed:** it is faster") where the label repeats the sentence. Write the sentence. A bold lead-in that ends in a period and is followed by new detail ("**Schema in TypeScript.** Tables live in one file.") is fine.
- **Bold on every name or acronym.** Keep bold for the one term the reader must not miss.
- **Stacked hedges**: "may potentially", "could possibly help to". One hedge, or none.
