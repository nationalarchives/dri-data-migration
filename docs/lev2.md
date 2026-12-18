# Changes in the code for exporting redactions from LEV 2 assets
LEV 2 assets have redactions that are not explicitly listed in the XML, so we have to figure them out. 
From examining the data, we concluded that all redactions have files under a path `RED 1`. As a result, 
we are using that path ref to identify redactions. We then add them to the graph with the correct sequence.
In addition, there are 3 assets which are known to have redaction duplicates in the LEV 2 data. We use a 
hardcoded list of those IDs to filter out the duplicates and select only one. 

This is implemented in following steps:

1. When ingesting into staging graph, we look for files under `RED 1` path and add them to the graph with the correct sequence, so they are treated as redactions when exporting from the graph 
3. In the ontology, we have defined a property called `assetHasExcludedVariation` 
3. We make use of this to mark the duplicated variation as excluded.
4. When exporting, we filter out the excluded variations and only export the preferred one. 

Thus, without making any change to the source data, we can export the redactions correctly for LEV 2 assets.